using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Analysis;

namespace CoinBucket.Modules.Market.Application.Abstractions;

public sealed record OpenRouterChatCompletion(string Content, string ModelUsed);

public interface IOpenRouterClient
{
    IReadOnlyList<AiModelOptionDto> GetConfiguredModels();

    Task<Result<OpenRouterChatCompletion>> CompleteChatAsync(
        IReadOnlyList<AiChatMessageDto> messages,
        string? preferredModel,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Streams one chat-completion turn with optional tool calling. Tries the preferred model first, then the
    /// configured fallbacks; every attempt is reported through <see cref="LlmStreamUpdate"/> so callers can
    /// discard partial output of a model that failed mid-stream.
    /// </summary>
    IAsyncEnumerable<LlmStreamUpdate> StreamChatAsync(LlmChatRequest request, CancellationToken cancellationToken);
}

/// <summary>One message of an OpenAI-compatible chat transcript (system, user, assistant or tool).</summary>
public sealed record LlmMessage(
    string Role,
    string? Content,
    IReadOnlyList<LlmToolCall>? ToolCalls = null,
    string? ToolCallId = null
)
{
    public static LlmMessage System(string content) => new("system", content);

    public static LlmMessage User(string content) => new("user", content);

    public static LlmMessage Assistant(string? content, IReadOnlyList<LlmToolCall>? toolCalls = null) =>
        new("assistant", content, toolCalls is { Count: > 0 } ? toolCalls : null);

    public static LlmMessage Tool(string toolCallId, string content) => new("tool", content, null, toolCallId);
}

/// <summary>A function call requested by the model. <see cref="ArgumentsJson"/> is the raw JSON object text.</summary>
public sealed record LlmToolCall(string Id, string Name, string ArgumentsJson);

/// <summary>A function the model may call. <see cref="Parameters"/> is a JSON-schema object.</summary>
public sealed record LlmToolDefinition(string Name, string Description, JsonElement Parameters);

/// <param name="Models">Models to try, in order. Empty means the configured default + fallbacks.</param>
/// <param name="ToolChoice">"auto" (default) or "none" to force a text-only answer while keeping tool history valid.</param>
public sealed record LlmChatRequest(
    IReadOnlyList<LlmMessage> Messages,
    IReadOnlyList<LlmToolDefinition> Tools,
    IReadOnlyList<string> Models,
    string ToolChoice = "auto",
    int MaxTokens = 2400,
    double Temperature = 0.2d
);

/// <summary>Events produced while streaming a chat turn.</summary>
public abstract record LlmStreamUpdate
{
    /// <summary>A model attempt started.</summary>
    public sealed record ModelStarted(string Model) : LlmStreamUpdate;

    /// <summary>Answer text produced by the current model.</summary>
    public sealed record ContentDelta(string Text) : LlmStreamUpdate;

    /// <summary>Reasoning ("thinking") text produced by the current model, when the model exposes it.</summary>
    public sealed record ReasoningDelta(string Text) : LlmStreamUpdate;

    /// <summary>The current model attempt failed; output it already produced must be discarded.</summary>
    public sealed record ModelFailed(string Model, string Reason) : LlmStreamUpdate;

    /// <summary>The turn finished. <see cref="ToolCalls"/> is empty when the model answered directly.</summary>
    public sealed record Completed(string Model, IReadOnlyList<LlmToolCall> ToolCalls) : LlmStreamUpdate;

    /// <summary>No model could serve the turn (missing key, rate limits, outages, no tool support...).</summary>
    public sealed record Unavailable(string Reason) : LlmStreamUpdate;
}
