namespace CoinBucket.Modules.Kyc.Application.Webhooks;

/// <summary>
/// A provider webhook after signature verification and parsing (KYC-002-BE2). Carries only review
/// metadata — never documents, images or the raw body. <see cref="EventKey"/> is the SHA-256 of the raw
/// body, which makes duplicate deliveries detectable without storing the payload.
/// </summary>
public sealed record KycWebhookEvent(
    string EventKey,
    string Provider,
    string EventType,
    string? ProviderApplicantId,
    string? ExternalUserId,
    string? LevelName,
    string? ReviewAnswer,
    string? RejectType,
    IReadOnlyList<string> RejectLabels,
    string? ClientComment,
    string? CorrelationId,
    DateTimeOffset? CreatedAt
);
