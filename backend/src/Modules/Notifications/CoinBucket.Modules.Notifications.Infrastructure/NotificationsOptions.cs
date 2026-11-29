namespace CoinBucket.Modules.Notifications.Infrastructure;

/// <summary>
/// Notifications module settings, bound from the "Notifications" section. Code defaults target local
/// development; production overrides via env vars. The SMTP settings themselves are shared with Identity
/// under "Email:Smtp" (Mailpit in dev) — see <see cref="Emails.NotificationSmtpOptions"/>.
/// </summary>
public sealed class NotificationsOptions
{
    public const string SectionName = "Notifications";

    public string DefaultLocale { get; init; } = "vi";

    public EmailOutboxOptions Outbox { get; init; } = new();

    public EmailDispatchOptions Email { get; init; } = new();
}

public sealed class EmailDispatchOptions
{
    public int PollIntervalSeconds { get; init; } = 5;

    public int BatchSize { get; init; } = 20;

    public int MaxAttempts { get; init; } = 8;

    public int RetentionDays { get; init; } = 30;
}

public sealed class EmailOutboxOptions
{
    /// <summary>Turns the outbox worker off entirely (e.g. for tools that must not send email).</summary>
    public bool Enabled { get; init; } = true;

    public int PollSeconds { get; init; } = 5;

    public int BatchSize { get; init; } = 20;

    /// <summary>Delivery attempts before a row is marked Failed (exponential backoff in between).</summary>
    public int MaxAttempts { get; init; } = 5;

    /// <summary>First retry delay; doubles on every further failure (30s, 60s, 120s, 240s...).</summary>
    public int BaseBackoffSeconds { get; init; } = 30;

    /// <summary>
    /// How long a claimed-but-unfinished row stays invisible before it becomes due again (crash recovery).
    /// </summary>
    public int VisibilitySeconds { get; init; } = 120;

    public EmailOutboxLeadershipOptions Leadership { get; init; } = new();
}

public sealed class EmailOutboxLeadershipOptions
{
    public string LockKey { get; init; } = "coinbucket:notifications:email-outbox-leader";

    public int LeaseSeconds { get; init; } = 15;

    public int RenewSeconds { get; init; } = 5;
}
