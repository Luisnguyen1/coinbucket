using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Analysis;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Infrastructure.Ai;

internal sealed partial class OpenRouterClient(
    HttpClient httpClient,
    IOptions<OpenRouterOptions> options,
    ILogger<OpenRouterClient> logger
) : IOpenRouterClient
{
    private const int DefaultMaxTokens = 1600;
    private const double DefaultTemperature = 0.15d;
    private static readonly TimeSpan PerModelTimeout = TimeSpan.FromSeconds(18);
    private static readonly TimeSpan TotalBudgetTimeout = TimeSpan.FromSeconds(38);

    // Streaming agent turns: free models can queue for a while before the first token, then stream steadily.
    private const int MaxModelsPerTurn = 4;
    private static readonly TimeSpan FirstChunkTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan IdleChunkTimeout = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StreamTurnBudget = TimeSpan.FromSeconds(90);

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    private static readonly Dictionary<string, (string Label, string Provider)> KnownModels = new(
        StringComparer.OrdinalIgnoreCase
    )
    {
        ["openrouter/free"] = ("OpenRouter Free Router", "OpenRouter"),
        ["google/gemma-4-31b-it:free"] = ("Gemma 4 31B IT (Free)", "Google"),
        ["google/gemma-4-26b-a4b-it:free"] = ("Gemma 4 26B A4B (Free)", "Google"),
        ["nvidia/nemotron-3.5-lightning:free"] = ("Nemotron 3.5 Lightning (Free)", "NVIDIA"),
        ["nvidia/nemotron-3-nano-omni-30b-a3b-reasoning:free"] = ("Nemotron 3 Nano Omni 30B (Free)", "NVIDIA"),
    };

    public IReadOnlyList<AiModelOptionDto> GetConfiguredModels()
    {
        var settings = options.Value;
        var ordered = BuildCandidateModels(null, settings);

        return ordered
            .Select(id =>
            {
                var (label, provider) = DescribeModel(id);
                var isDefault = string.Equals(id, settings.DefaultModel, StringComparison.OrdinalIgnoreCase);
                var isFree =
                    id.EndsWith(":free", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(id, "openrouter/free", StringComparison.OrdinalIgnoreCase);
                return new AiModelOptionDto(id, label, provider, isDefault, isFree);
            })
            .ToList();
    }

    public async Task<Result<OpenRouterChatCompletion>> CompleteChatAsync(
        IReadOnlyList<AiChatMessageDto> messages,
        string? preferredModel,
        CancellationToken cancellationToken
    )
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            LogMissingApiKey(logger);
            return Error.Unavailable("Market.AiUnavailable", "OpenRouter API key is not configured.");
        }

        var candidates = BuildCandidateModels(preferredModel, settings);
        if (candidates.Count == 0)
        {
            return Error.Unavailable("Market.AiUnavailable", "No OpenRouter models are configured.");
        }

        using var totalCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        totalCts.CancelAfter(TotalBudgetTimeout);

        foreach (var model in candidates)
        {
            if (totalCts.IsCancellationRequested)
            {
                break;
            }

            var outcome = await TryCompleteSingleModelAsync(model, messages, settings.ApiKey, totalCts.Token);
            if (outcome is not null)
            {
                return Result.Success(new OpenRouterChatCompletion(outcome, model));
            }
        }

        return Error.Unavailable("Market.AiUnavailable", "All configured AI models are currently unavailable.");
    }

    private async Task<string?> TryCompleteSingleModelAsync(
        string model,
        IReadOnlyList<AiChatMessageDto> messages,
        string apiKey,
        CancellationToken cancellationToken
    )
    {
        var isReasoningModel =
            model.Contains("nemotron", StringComparison.OrdinalIgnoreCase)
            || model.Contains("reasoning", StringComparison.OrdinalIgnoreCase);

        var payload = new OpenRouterChatRequest(
            model,
            [.. messages.Select(m => new OpenRouterMessage(m.Role, m.Content))],
            DefaultMaxTokens,
            DefaultTemperature,
            isReasoningModel ? new OpenRouterReasoning("none") : null
        );

        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attemptCts.CancelAfter(PerModelTimeout);

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
            {
                Content = JsonContent.Create(payload, options: JsonOptions),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

            using var response = await httpClient.SendAsync(
                request,
                HttpCompletionOption.ResponseHeadersRead,
                attemptCts.Token
            );

            if (!response.IsSuccessStatusCode)
            {
                LogModelHttpFailure(logger, model, (int)response.StatusCode);
                return null;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(attemptCts.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: attemptCts.Token);

            var content = ExtractChoiceContent(doc.RootElement);
            if (!string.IsNullOrWhiteSpace(content))
            {
                return content.Trim();
            }

            var hasReasoning = HasReasoningOutput(doc.RootElement);
            LogModelEmptyContent(logger, model, hasReasoning);
            return null;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            LogModelRequestException(logger, model, ex);
            return null;
        }
    }

    public async IAsyncEnumerable<LlmStreamUpdate> StreamChatAsync(
        LlmChatRequest request,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ApiKey))
        {
            LogMissingApiKey(logger);
            yield return new LlmStreamUpdate.Unavailable("not_configured");
            yield break;
        }

        var candidates = BuildCandidateModelList(request.Models, settings).Take(MaxModelsPerTurn).ToList();
        using var budgetCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budgetCts.CancelAfter(StreamTurnBudget);

        foreach (var model in candidates)
        {
            if (budgetCts.IsCancellationRequested)
            {
                break;
            }

            yield return new LlmStreamUpdate.ModelStarted(model);

            var failed = false;
            await using var attempt = StreamSingleModelAsync(model, request, settings.ApiKey, budgetCts.Token)
                .GetAsyncEnumerator(budgetCts.Token);
            while (true)
            {
                LlmStreamUpdate? update = null;
                try
                {
                    if (!await attempt.MoveNextAsync())
                    {
                        break;
                    }

                    update = attempt.Current;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (Exception ex)
                    when (ex
                            is HttpRequestException
                                or OperationCanceledException
                                or JsonException
                                or IOException
                                or InvalidOperationException
                    )
                {
                    LogModelRequestException(logger, model, ex);
                    failed = true;
                }

                if (failed)
                {
                    yield return new LlmStreamUpdate.ModelFailed(model, "request_failed");
                    break;
                }

                yield return update!;
                if (update is LlmStreamUpdate.Completed)
                {
                    yield break;
                }

                if (update is LlmStreamUpdate.ModelFailed)
                {
                    break;
                }
            }
        }

        yield return new LlmStreamUpdate.Unavailable("all_models_failed");
    }

    /// <summary>
    /// One streamed attempt against one model. Yields deltas, then either <see cref="LlmStreamUpdate.Completed"/>
    /// or <see cref="LlmStreamUpdate.ModelFailed"/> (HTTP errors, in-stream errors, empty output).
    /// Network failures and timeouts surface as exceptions handled by the caller.
    /// </summary>
    private async IAsyncEnumerable<LlmStreamUpdate> StreamSingleModelAsync(
        string model,
        LlmChatRequest request,
        string apiKey,
        [EnumeratorCancellation] CancellationToken cancellationToken
    )
    {
        using var attemptCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        attemptCts.CancelAfter(FirstChunkTimeout);

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions")
        {
            Content = new StringContent(BuildStreamPayload(model, request), Encoding.UTF8, "application/json"),
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        httpRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        using var response = await httpClient.SendAsync(
            httpRequest,
            HttpCompletionOption.ResponseHeadersRead,
            attemptCts.Token
        );

        if (!response.IsSuccessStatusCode)
        {
            LogModelHttpFailure(logger, model, (int)response.StatusCode);
            yield return new LlmStreamUpdate.ModelFailed(model, $"http_{(int)response.StatusCode}");
            yield break;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(attemptCts.Token);
        using var reader = new StreamReader(stream, Encoding.UTF8);

        var toolCalls = new SortedDictionary<int, ToolCallBuilder>();
        var sawContent = false;
        string? streamError = null;

        while (await reader.ReadLineAsync(attemptCts.Token) is { } line)
        {
            attemptCts.CancelAfter(IdleChunkTimeout);
            if (!line.StartsWith("data:", StringComparison.Ordinal))
            {
                continue; // blank separators and ": OPENROUTER PROCESSING" keep-alives
            }

            var data = line[5..].Trim();
            if (data == "[DONE]")
            {
                break;
            }

            using var chunk = JsonDocument.Parse(data);
            var root = chunk.RootElement;
            if (root.TryGetProperty("error", out var error))
            {
                // Provider details (quota/tier) stay in server logs; clients only see a fixed code.
                var detail = error.TryGetProperty("message", out var msg) ? msg.GetString() : null;
                LogModelStreamFailure(logger, model, detail ?? "stream_error");
                streamError = "stream_error";
                break;
            }

            if (
                !root.TryGetProperty("choices", out var choices)
                || choices.ValueKind != JsonValueKind.Array
                || choices.GetArrayLength() == 0
            )
            {
                continue;
            }

            var choice = choices[0];
            if (choice.TryGetProperty("finish_reason", out var finish) && finish.ValueKind == JsonValueKind.String)
            {
                if (finish.GetString() == "error")
                {
                    streamError = "finish_reason_error";
                }
            }

            if (!choice.TryGetProperty("delta", out var delta) || delta.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            if (ReadString(delta, "reasoning") is { Length: > 0 } reasoning)
            {
                yield return new LlmStreamUpdate.ReasoningDelta(reasoning);
            }

            if (ReadString(delta, "content") is { Length: > 0 } content)
            {
                sawContent = true;
                yield return new LlmStreamUpdate.ContentDelta(content);
            }

            if (delta.TryGetProperty("tool_calls", out var calls) && calls.ValueKind == JsonValueKind.Array)
            {
                foreach (var call in calls.EnumerateArray())
                {
                    var index =
                        call.TryGetProperty("index", out var idx) && idx.TryGetInt32(out var i) ? i : toolCalls.Count;
                    if (!toolCalls.TryGetValue(index, out var builder))
                    {
                        builder = new ToolCallBuilder();
                        toolCalls[index] = builder;
                    }

                    if (ReadString(call, "id") is { Length: > 0 } id)
                    {
                        builder.Id = id;
                    }

                    if (call.TryGetProperty("function", out var function) && function.ValueKind == JsonValueKind.Object)
                    {
                        builder.Name.Append(ReadString(function, "name"));
                        builder.Arguments.Append(ReadString(function, "arguments"));
                    }
                }
            }
        }

        var completedCalls = toolCalls
            .Values.Where(b => b.Name.Length > 0)
            .Select(b => new LlmToolCall(b.Id ?? string.Empty, b.Name.ToString().Trim(), b.Arguments.ToString()))
            .ToList();

        if (streamError is not null || (!sawContent && completedCalls.Count == 0))
        {
            LogModelStreamFailure(logger, model, streamError ?? "empty_output");
            yield return new LlmStreamUpdate.ModelFailed(model, streamError ?? "empty_output");
            yield break;
        }

        yield return new LlmStreamUpdate.Completed(model, completedCalls);
    }

    private static string BuildStreamPayload(string model, LlmChatRequest request)
    {
        var messages = new JsonArray();
        foreach (var message in request.Messages)
        {
            var node = new JsonObject { ["role"] = message.Role, ["content"] = message.Content };
            if (message.ToolCalls is { Count: > 0 } calls)
            {
                node["tool_calls"] = new JsonArray([
                    .. calls.Select(c =>
                        (JsonNode)
                            new JsonObject
                            {
                                ["id"] = c.Id,
                                ["type"] = "function",
                                ["function"] = new JsonObject
                                {
                                    ["name"] = c.Name,
                                    ["arguments"] = string.IsNullOrWhiteSpace(c.ArgumentsJson) ? "{}" : c.ArgumentsJson,
                                },
                            }
                    ),
                ]);
            }

            if (message.ToolCallId is not null)
            {
                node["tool_call_id"] = message.ToolCallId;
            }

            messages.Add(node);
        }

        var payload = new JsonObject
        {
            ["model"] = model,
            ["messages"] = messages,
            ["stream"] = true,
            ["max_tokens"] = request.MaxTokens,
            ["temperature"] = request.Temperature,
        };

        if (request.Tools.Count > 0)
        {
            payload["tools"] = new JsonArray([
                .. request.Tools.Select(t =>
                    (JsonNode)
                        new JsonObject
                        {
                            ["type"] = "function",
                            ["function"] = new JsonObject
                            {
                                ["name"] = t.Name,
                                ["description"] = t.Description,
                                ["parameters"] = JsonNode.Parse(t.Parameters.GetRawText()),
                            },
                        }
                ),
            ]);
            payload["tool_choice"] = request.ToolChoice;
        }

        return payload.ToJsonString();
    }

    private static string? ReadString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static List<string> BuildCandidateModels(string? preferredModel, OpenRouterOptions settings) =>
        BuildCandidateModelList(preferredModel is null ? [] : [preferredModel], settings);

    /// <summary>
    /// Preferred models first, then the configured default and fallbacks. Preferences outside the configured set
    /// are ignored so callers cannot route traffic (and cost) to arbitrary models on our key.
    /// </summary>
    private static List<string> BuildCandidateModelList(
        IReadOnlyList<string> preferredModels,
        OpenRouterOptions settings
    )
    {
        var configured = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfNew(List<string> target, string? id)
        {
            if (!string.IsNullOrWhiteSpace(id) && seen.Add(id.Trim()))
            {
                target.Add(id.Trim());
            }
        }

        AddIfNew(configured, settings.DefaultModel);
        foreach (var fallback in settings.FallbackModels)
        {
            AddIfNew(configured, fallback);
        }

        var ordered = preferredModels
            .Where(p => configured.Contains(p.Trim(), StringComparer.OrdinalIgnoreCase))
            .Select(p => configured.First(c => string.Equals(c, p.Trim(), StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        ordered.AddRange(configured.Where(c => !ordered.Contains(c, StringComparer.OrdinalIgnoreCase)));
        return ordered;
    }

    private sealed class ToolCallBuilder
    {
        public string? Id { get; set; }

        public StringBuilder Name { get; } = new();

        public StringBuilder Arguments { get; } = new();
    }

    private static (string Label, string Provider) DescribeModel(string id)
    {
        if (KnownModels.TryGetValue(id, out var known))
        {
            return known;
        }

        var slashIdx = id.IndexOf('/');
        var providerRaw = slashIdx > 0 ? id[..slashIdx] : "OpenRouter";
        var nameRaw = slashIdx >= 0 && slashIdx + 1 < id.Length ? id[(slashIdx + 1)..] : id;

        var provider = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(providerRaw);
        var label = nameRaw.Replace('-', ' ').Replace(":free", " (Free)", StringComparison.OrdinalIgnoreCase);
        return (CultureInfo.InvariantCulture.TextInfo.ToTitleCase(label), provider);
    }

    private static string? ExtractChoiceContent(JsonElement root)
    {
        if (
            !root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0
        )
        {
            return null;
        }

        var first = choices[0];
        if (!first.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (message.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.String)
        {
            return content.GetString();
        }

        return null;
    }

    private static bool HasReasoningOutput(JsonElement root)
    {
        if (
            !root.TryGetProperty("choices", out var choices)
            || choices.ValueKind != JsonValueKind.Array
            || choices.GetArrayLength() == 0
        )
        {
            return false;
        }

        return choices[0].TryGetProperty("message", out var message)
            && message.TryGetProperty("reasoning", out var reasoning)
            && reasoning.ValueKind == JsonValueKind.String
            && !string.IsNullOrWhiteSpace(reasoning.GetString());
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "OpenRouter API key is not configured; using quantitative fallback analysis"
    )]
    private static partial void LogMissingApiKey(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "OpenRouter model {Model} returned HTTP {StatusCode}; trying next fallback model"
    )]
    private static partial void LogModelHttpFailure(ILogger logger, string model, int statusCode);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "OpenRouter model {Model} returned empty content (hasReasoning={HasReasoning}); trying next fallback model"
    )]
    private static partial void LogModelEmptyContent(ILogger logger, string model, bool hasReasoning);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "OpenRouter request to model {Model} failed; trying next fallback model"
    )]
    private static partial void LogModelRequestException(ILogger logger, string model, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "OpenRouter model {Model} stream ended without usable output ({Reason}); trying next fallback model"
    )]
    private static partial void LogModelStreamFailure(ILogger logger, string model, string reason);

    private sealed record OpenRouterChatRequest(
        string Model,
        IReadOnlyList<OpenRouterMessage> Messages,
        int MaxTokens,
        double Temperature,
        OpenRouterReasoning? Reasoning
    );

    private sealed record OpenRouterMessage(string Role, string Content);

    private sealed record OpenRouterReasoning(string Effort);
}
