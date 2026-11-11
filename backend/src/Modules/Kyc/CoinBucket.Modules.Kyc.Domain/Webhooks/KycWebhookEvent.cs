namespace CoinBucket.Modules.Kyc.Domain.Webhooks;

/// <summary>
/// A processed provider webhook event (KYC-002), keyed by the provider's event id: inserting a row is
/// the idempotency fence — a replayed event hits the primary key and is acknowledged without reprocessing.
/// </summary>
public sealed class KycWebhookEvent
{
    // Required by EF Core.
    private KycWebhookEvent() { }

    /// <summary>Provider event id (string PK).</summary>
    public string Id { get; private set; } = string.Empty;

    public string ProviderReference { get; private set; } = string.Empty;

    /// <summary>Raw payload (jsonb) for forensics.</summary>
    public string? PayloadJson { get; private set; }

    public DateTimeOffset ReceivedAt { get; private set; }

    public static KycWebhookEvent Create(
        string id,
        string providerReference,
        string? payloadJson,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = id,
            ProviderReference = providerReference,
            PayloadJson = payloadJson,
            ReceivedAt = now,
        };
}
