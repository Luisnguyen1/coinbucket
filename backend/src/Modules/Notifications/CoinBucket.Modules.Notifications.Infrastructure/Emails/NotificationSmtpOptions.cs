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

    /// <summary>Sender address. When unset, the shared <c>Email:FromAddress</c> is used (see NotificationsModule).</summary>
    public string From { get; set; } = "no-reply@coinbucket.localhost";

    /// <summary>Sender name. When unset, the shared <c>Email:FromName</c> is used.</summary>
    public string FromName { get; set; } = "CoinBucket";

    /// <summary>"None", "StartTls" or "SslOnConnect" (port 465), shared with Identity; unset = STARTTLS when offered.</summary>
    public string? SecureSocket { get; init; }
}
