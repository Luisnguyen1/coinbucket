namespace CoinBucket.Modules.Notifications.Infrastructure.Emails;

/// <summary>
/// SMTP delivery settings for notification emails, bound from the shared "Email:Smtp" section (the same
/// Mailpit container in local dev, the same provider in production). Identity keeps its own copy for its
/// auth-critical emails; modules never share code, only configuration keys.
/// </summary>
public sealed class NotificationSmtpOptions
{
    public const string SectionName = "Email:Smtp";

    public string Host { get; init; } = "localhost";

    public int Port { get; init; } = 1025;

    public string? Username { get; init; }

    public string? Password { get; init; }

    public string From { get; init; } = "no-reply@coinbucket.localhost";

    public string FromName { get; init; } = "CoinBucket";
}
