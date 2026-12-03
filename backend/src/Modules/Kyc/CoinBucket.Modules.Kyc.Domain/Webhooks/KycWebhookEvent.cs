namespace CoinBucket.Modules.Kyc.Domain.Webhooks;

/// <summary>
/// A processed provider webhook event (KYC-002-BE2), keyed by the SHA-256 hash of the raw body.
/// This is the idempotency fence — a replayed event hits the primary key and is acknowledged without reprocessing.
/// </summary>
public sealed class KycWebhookEvent
{
    public const int ProviderMaxLength = 32;
    public const int EventTypeMaxLength = 64;
    public const int StatusMaxLength = 16;
    public const int ErrorMaxLength = 1000;

    // Required by EF Core.
    private KycWebhookEvent() { }

    /// <summary>SHA-256 hex of the raw webhook body (string PK).</summary>
    public string Id { get; private set; } = string.Empty;

    /// <summary>Provider name (e.g., "sumsub", "fake").</summary>
    public string Provider { get; private set; } = string.Empty;

    /// <summary>Provider event type (e.g., "applicantReviewed").</summary>
    public string EventType { get; private set; } = string.Empty;

    /// <summary>Provider applicant id from the webhook.</summary>
    public string? ProviderApplicantId { get; private set; }

    /// <summary>When the webhook was received.</summary>
    public DateTimeOffset ReceivedAt { get; private set; }

    /// <summary>When the webhook was processed; null if not yet processed.</summary>
    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>Status: Received, Processed, Ignored, Failed.</summary>
    public string Status { get; private set; } = "Received";

    /// <summary>Error message if processing failed.</summary>
    public string? Error { get; private set; }

    public static KycWebhookEvent Create(
        string eventKey,
        string provider,
        string eventType,
        string? providerApplicantId,
        DateTimeOffset now
    ) =>
        new()
        {
            Id = eventKey,
            Provider = provider,
            EventType = eventType,
            ProviderApplicantId = providerApplicantId,
            ReceivedAt = now,
            Status = "Received",
        };

    public void MarkProcessed(string status, string? error, DateTimeOffset now)
    {
        Status = status;
        ProcessedAt = now;
        Error = error;
    }
}
