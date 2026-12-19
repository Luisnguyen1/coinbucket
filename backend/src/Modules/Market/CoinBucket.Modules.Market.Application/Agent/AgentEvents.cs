using System.Text.Json.Serialization;

namespace CoinBucket.Modules.Market.Application.Agent;

/// <summary>A chat turn sent by the client. Only user/assistant text is accepted; tool traffic stays server-side.</summary>
public sealed record AgentChatMessage(string Role, string Content);

/// <summary>Compact coin card the UI renders next to an answer (evidence / quick links).</summary>
public sealed record AgentCoinCard(
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    decimal? Price,
    decimal? Change24hPct,
    int? Rank = null,
    string? TrendSignal = null,
    int? CompositeScore = null
);

/// <summary>A navigation shortcut the agent offers the user (relative in-app href).</summary>
public sealed record AgentLink(string Label, string Href);

/// <summary>
/// Server-sent event emitted while the agent works. Serialized polymorphically with a <c>type</c> discriminator
/// so the browser can switch on it.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(AgentStartedEvent), "started")]
[JsonDerivedType(typeof(AgentModelEvent), "model")]
[JsonDerivedType(typeof(AgentStepEvent), "step")]
[JsonDerivedType(typeof(AgentDeltaEvent), "delta")]
[JsonDerivedType(typeof(AgentReasoningEvent), "reasoning")]
[JsonDerivedType(typeof(AgentRetryEvent), "retry")]
[JsonDerivedType(typeof(AgentToolStartEvent), "tool_start")]
[JsonDerivedType(typeof(AgentToolEndEvent), "tool_end")]
[JsonDerivedType(typeof(AgentDoneEvent), "done")]
[JsonDerivedType(typeof(AgentErrorEvent), "error")]
public abstract record AgentEvent;

/// <summary>First event: tells the UI which capabilities are on for this run.</summary>
public sealed record AgentStartedEvent(bool Authenticated, IReadOnlyList<string> Tools) : AgentEvent;

/// <summary>The model now answering (changes when a model fails and the next fallback takes over).</summary>
public sealed record AgentModelEvent(string Model) : AgentEvent;

/// <summary>A new reasoning/answer step starts (one LLM call). Text of a new step starts a new paragraph.</summary>
public sealed record AgentStepEvent(int Index) : AgentEvent;

public sealed record AgentDeltaEvent(string Text) : AgentEvent;

public sealed record AgentReasoningEvent(string Text) : AgentEvent;

/// <summary>The model failed mid-step: drop text and reasoning streamed since the last <see cref="AgentStepEvent"/>.</summary>
public sealed record AgentRetryEvent(string Reason) : AgentEvent;

public sealed record AgentToolStartEvent(
    string Id,
    string Name,
    string Label,
    IReadOnlyDictionary<string, object?> Arguments
) : AgentEvent;

/// <param name="Mutated">Which user data the tool changed ("watchlist" / "alerts"), so the UI can refresh it.</param>
public sealed record AgentToolEndEvent(
    string Id,
    string Name,
    bool Ok,
    string Summary,
    long DurationMs,
    IReadOnlyList<AgentCoinCard> Coins,
    AgentLink? Link,
    string? Mutated
) : AgentEvent;

/// <param name="UsedFallback">True when no LLM was reachable and the deterministic quantitative report answered.</param>
public sealed record AgentDoneEvent(
    string Model,
    bool UsedFallback,
    IReadOnlyList<AgentCoinCard> Coins,
    IReadOnlyList<AgentLink> Links,
    IReadOnlyList<string> Suggestions,
    DateTimeOffset GeneratedAt
) : AgentEvent;

public sealed record AgentErrorEvent(string Message) : AgentEvent;
