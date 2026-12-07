using CoinBucket.Modules.Notifications.Domain.Preferences;

namespace CoinBucket.Modules.Notifications.Domain.Emails;

public enum EmailOutboxStatus
{
    Pending = 1,
    Sending = 2,
    Sent = 3,
    Failed = 4,
}

/// <summary>The versioned templates owned by this module; rendering happens at send time from the stored locale.</summary>
public enum EmailTemplate
{
    Welcome = 1,
    SecurityAlert = 2,
    KycStatusChanged = 3,
    PriceAlert = 4,
    KycExpiring = 5,
    KycExpired = 6,
}

/// <summary>
/// One queued transactional email (outbox pattern, NTF-001). Enqueued with a template + parameters + locale;
/// the worker renders the localized content at send time, delivers over SMTP and retries failures with
/// exponential backoff until <see cref="Attempts"/> reaches the configured maximum, when the row is marked
/// <see cref="EmailOutboxStatus.Failed"/> with <see cref="LastError"/> for visibility.
/// </summary>
public sealed class EmailOutbox
{
    public const int ToEmailMaxLength = 256;
    public const int LastErrorMaxLength = 500;

    // Required by EF Core.
    private EmailOutbox() { }

    public EmailOutbox(
        Guid? userId,
        string toEmail,
        NotificationCategory category,
        EmailTemplate template,
        string? templateParams,
        string locale,
        DateTimeOffset createdAt
    )
    {
        UserId = userId;
        ToEmail = toEmail;
        Category = category;
        Template = template;
        TemplateParams = templateParams;
        Locale = locale;
        CreatedAt = createdAt;
        Status = EmailOutboxStatus.Pending;
        NextAttemptAt = createdAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    /// <summary>Owner's id when the recipient is a registered user (locale + preference checks); null for anonymous addresses.</summary>
    public Guid? UserId { get; private set; }

    public string ToEmail { get; private set; } = string.Empty;

    public NotificationCategory Category { get; private set; }

    public EmailTemplate Template { get; private set; }

    /// <summary>Serialized template parameters (jsonb). Never logged: may contain personalization data.</summary>
    public string? TemplateParams { get; private set; }

    /// <summary>Locale resolved at enqueue time ("vi" default); the template is rendered from it at send time.</summary>
    public string Locale { get; private set; } = "vi";

    /// <summary>Rendered subject/body, filled the first time the worker processes the row.</summary>
    public string? Subject { get; private set; }

    public string? BodyText { get; private set; }

    public string? BodyHtml { get; private set; }

    public EmailOutboxStatus Status { get; private set; }

    public int Attempts { get; private set; }

    /// <summary>When the next attempt is due; also the visibility timeout while the row is claimed as Sending.</summary>
    public DateTimeOffset NextAttemptAt { get; private set; }

    public string? LastError { get; private set; }

    public DateTimeOffset? SentAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsDue(DateTimeOffset now) =>
        Status is EmailOutboxStatus.Pending or EmailOutboxStatus.Sending && NextAttemptAt <= now;

    /// <summary>
    /// Claims the row for a delivery attempt. The visibility timeout moves <see cref="NextAttemptAt"/> forward:
    /// if the worker dies mid-send, the row becomes due again once the timeout passes (crash recovery without
    /// a second lock around delivery).
    /// </summary>
    public void ClaimForSending(DateTimeOffset now, TimeSpan visibilityTimeout)
    {
        Status = EmailOutboxStatus.Sending;
        NextAttemptAt = now + visibilityTimeout;
    }

    /// <summary>Caches the rendered content on the row (rendered once at send time, kept for auditability).</summary>
    public void ApplyRenderedContent(string subject, string bodyText, string bodyHtml)
    {
        Subject = subject;
        BodyText = bodyText;
        BodyHtml = bodyHtml;
    }

    public void MarkSent(DateTimeOffset sentAt)
    {
        Status = EmailOutboxStatus.Sent;
        SentAt = sentAt;
        LastError = null;
    }

    /// <summary>
    /// Records a delivery attempt that will not be retried: the user opted out of this category on the email
    /// channel. Stored as Failed with an explicit reason so support can see why nothing was delivered.
    /// </summary>
    public void MarkSuppressed(string reason, DateTimeOffset at)
    {
        Status = EmailOutboxStatus.Failed;
        LastError = Truncate(reason);
        NextAttemptAt = at;
    }

    /// <summary>
    /// Records a failed attempt: schedules an exponential-backoff retry (base * 2^(attempts-1)) or, once
    /// <paramref name="maxAttempts"/> attempts have been made, marks the row Failed for visibility.
    /// </summary>
    public void MarkAttemptFailed(string error, DateTimeOffset now, int maxAttempts, TimeSpan baseBackoff)
    {
        Attempts++;
        LastError = Truncate(error);

        if (Attempts >= maxAttempts)
        {
            Status = EmailOutboxStatus.Failed;
            NextAttemptAt = now;
            return;
        }

        Status = EmailOutboxStatus.Pending;
        var backoff = TimeSpan.FromSeconds(baseBackoff.TotalSeconds * Math.Pow(2, Attempts - 1));
        NextAttemptAt = now + backoff;
    }

    /// <summary>Backoff before the retry after the n-th failed attempt (1-based), for tests and telemetry.</summary>
    public static TimeSpan BackoffAfter(int failedAttempts, TimeSpan baseBackoff) =>
        TimeSpan.FromSeconds(baseBackoff.TotalSeconds * Math.Pow(2, Math.Max(0, failedAttempts - 1)));

    private static string Truncate(string value) =>
        value.Length <= LastErrorMaxLength ? value : value[..LastErrorMaxLength];
}
