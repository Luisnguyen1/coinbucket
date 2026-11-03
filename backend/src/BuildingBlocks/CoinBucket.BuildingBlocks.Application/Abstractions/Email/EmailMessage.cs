namespace CoinBucket.BuildingBlocks.Application.Abstractions.Email;

/// <summary>A transactional email ready to be queued. Both bodies are optional but should normally be provided.</summary>
public sealed record EmailMessage(
    string To,
    string Subject,
    string HtmlBody,
    string TextBody,
    string Category,
    IReadOnlyDictionary<string, string>? Headers = null
);
