using System.Globalization;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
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

    private static List<string> BuildCandidateModels(string? preferredModel, OpenRouterOptions settings)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var list = new List<string>();

        void AddIfNew(string? id)
        {
            if (!string.IsNullOrWhiteSpace(id))
            {
                var trimmed = id.Trim();
                if (seen.Add(trimmed))
                {
                    list.Add(trimmed);
                }
            }
        }

        AddIfNew(preferredModel);
        AddIfNew(settings.DefaultModel);
        foreach (var fallback in settings.FallbackModels)
        {
            AddIfNew(fallback);
        }

        return list;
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
