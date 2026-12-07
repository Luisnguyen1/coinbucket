namespace CoinBucket.Modules.Notifications.Contracts;

/// <summary>Notification categories. Security is always delivered on every channel (NTF-003).</summary>
public enum NotificationCategory
{
    Security = 1,
    Account = 2,
    Trading = 3,
    Marketing = 4,
}

/// <summary>
/// The versioned email templates owned by the Notifications module. Parameters are supplied through
/// <see cref="EmailNotificationRequest"/>; rendering (localized, Vietnamese-first) happens inside the module
/// at send time, so callers never format email bodies themselves.
/// </summary>
public enum NotificationEmailTemplate
{
    /// <summary>Account welcome email (triggered by Identity's UserRegisteredIntegrationEvent).</summary>
    Welcome = 1,

    /// <summary>Generic security notice: title + body supplied by the caller (e.g. new-device login).</summary>
    SecurityAlert = 2,

    /// <summary>KYC status change: title is the new status, body an optional detail line.</summary>
    KycStatusChanged = 3,

    /// <summary>Price alert (GRW-001 placeholder): title is the headline, body the detail.</summary>
    PriceAlert = 4,

    /// <summary>KYC verification is expiring soon (KYC-005).</summary>
    KycExpiring = 5,

    /// <summary>KYC tier expired and was downgraded (KYC-005).</summary>
    KycExpired = 6,
}

/// <summary>
/// One templated email to enqueue in the durable outbox. Localization: leave <see cref="Locale"/> empty to
/// resolve it from the user's Identity preferences (Vietnamese by default); only pass it explicitly when the
/// recipient has no account.
/// </summary>
/// <param name="UserId">Owner's id when the recipient is a user; used for locale resolution and preferences.</param>
/// <param name="ToEmail">Recipient address.</param>
/// <param name="Category">Delivery category; Email-channel preferences apply (except Security).</param>
/// <param name="Template">Template to render at send time.</param>
/// <param name="Locale">Optional locale override ("vi" or "en"); empty = resolve from preferences, default "vi".</param>
/// <param name="DisplayName">Greeting name; empty falls back to a generic greeting.</param>
/// <param name="Title">SecurityAlert title, KycStatusChanged status label, or PriceAlert headline.</param>
/// <param name="Body">SecurityAlert / PriceAlert message body, or KycStatusChanged detail line.</param>
/// <param name="ActionUrl">Optional action link rendered as a button.</param>
/// <param name="AntiPhishingCode">Optional anti-phishing code footer (SEC-004).</param>
public sealed record EmailNotificationRequest(
    Guid? UserId,
    string ToEmail,
    NotificationCategory Category,
    NotificationEmailTemplate Template,
    string Locale = "",
    string DisplayName = "",
    string? Title = null,
    string? Body = null,
    string? ActionUrl = null,
    string? AntiPhishingCode = null
);

/// <summary>
/// One in-app notification. Title and Body must arrive already localized (the caller knows the user's
/// context); the module persists them as given and pushes them to the user's connected clients.
/// </summary>
/// <param name="UserId">Recipient user id.</param>
/// <param name="Type">Stable dot-separated type, e.g. "welcome", "kyc.status", "trade.fill", "price.alert".</param>
/// <param name="Category">Delivery category; InApp-channel preferences apply (except Security).</param>
/// <param name="Data">Optional JSON payload (object or array) the UI can use to deep-link.</param>
public sealed record UserNotificationRequest(
    Guid UserId,
    string Type,
    NotificationCategory Category,
    string Title,
    string Body,
    string? Data = null
);

/// <summary>
/// In-process API other modules use to deliver notifications (NTF-001). This — and integration events — is
/// the ONLY way another module may trigger an email: never build email bodies or touch SMTP yourself.
/// </summary>
public interface INotificationsApi
{
    /// <summary>
    /// Enqueues a templated email in the durable outbox (rendered and retried with backoff by the module's
    /// worker). Non-blocking and infallible from the caller's perspective: failures are retried and surfaced
    /// inside the Notifications module.
    /// </summary>
    Task SendEmailAsync(EmailNotificationRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists an in-app notification and best-effort pushes it (plus the new unread count) to the user's
    /// connected clients over the <c>/hubs/notifications</c> SignalR hub.
    /// </summary>
    Task NotifyUserAsync(UserNotificationRequest request, CancellationToken cancellationToken = default);
}
