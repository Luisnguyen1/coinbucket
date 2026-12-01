namespace CoinBucket.Modules.Notifications.Domain.Emails;

public static class EmailMessageStatuses
{
    public const string Pending = "Pending";
    public const string Sending = "Sending";
    public const string Sent = "Sent";
    public const string Failed = "Failed";
}

/// <summary>
/// Durable email queue row (NTF-001). Template is rendered at send time from stored key/version/locale/model.
/// </summary>
public sealed class EmailMessage
{
    public const int ToEmailMaxLength = 256;
    public const int TemplateKeyMaxLength = 64;
    public const int LocaleMaxLength = 8;
    public const int CategoryMaxLength = 16;
    public const int DedupKeyMaxLength = 200;
    public const int StatusMaxLength = 16;
    public const int LastErrorMaxLength = 1000;

    private EmailMessage() { }

    public EmailMessage(
        Guid? userId,
        string toEmail,
        string templateKey,
        int templateVersion,
        string locale,
        string category,
        string? modelJson,
        string dedupKey,
        DateTimeOffset createdAt
    )
    {
        UserId = userId;
        ToEmail = toEmail;
        TemplateKey = templateKey;
        TemplateVersion = templateVersion;
        Locale = locale;
        Category = category;
        ModelJson = modelJson;
        DedupKey = dedupKey;
        Status = EmailMessageStatuses.Pending;
        NextAttemptAt = createdAt;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();
    public Guid? UserId { get; private set; }
    public string ToEmail { get; private set; } = string.Empty;
    public string TemplateKey { get; private set; } = string.Empty;
    public int TemplateVersion { get; private set; }
    public string Locale { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string? ModelJson { get; private set; }
    public string DedupKey { get; private set; } = string.Empty;
    public string Status { get; private set; } = EmailMessageStatuses.Pending;
    public int Attempts { get; private set; }
    public DateTimeOffset NextAttemptAt { get; private set; }
    public DateTimeOffset? LockedUntil { get; private set; }
    public string? LastError { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? SentAt { get; private set; }

    public void MarkSent(DateTimeOffset sentAt)
    {
        Status = EmailMessageStatuses.Sent;
        SentAt = sentAt;
        ModelJson = null;
        LastError = null;
        LockedUntil = null;
    }

    public void MarkFailed(string error, DateTimeOffset now, int maxAttempts, TimeSpan baseBackoff, Random random)
    {
        Attempts++;
        LastError = Truncate(error, LastErrorMaxLength);
        LockedUntil = null;
        if (Attempts >= maxAttempts)
        {
            Status = EmailMessageStatuses.Failed;
            NextAttemptAt = now;
            ModelJson = null;
            return;
        }

        Status = EmailMessageStatuses.Pending;
        var seconds = Math.Min(baseBackoff.TotalSeconds * Math.Pow(2, Attempts), 3600d);
        var jitterSeconds = random.Next(0, 5);
        NextAttemptAt = now + TimeSpan.FromSeconds(seconds + jitterSeconds);
    }

    private static string Truncate(string value, int max) => value.Length <= max ? value : value[..max];
}
