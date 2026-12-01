using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Notifications;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Abstractions;

/// <summary>
/// The Notifications module's unit of work. Handlers query it with LINQ directly (no repository layer for reads).
/// </summary>
public interface INotificationsDbContext
{
    DbSet<EmailOutbox> EmailOutbox { get; }

    DbSet<EmailMessage> EmailMessages { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<NotificationPreference> NotificationPreferences { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>One rendered outgoing email: subject plus plain-text and HTML alternatives of the same message.</summary>
public sealed record EmailContent(string Subject, string TextBody, string HtmlBody);

/// <summary>
/// SMTP delivery port for the outbox worker. Implemented with MailKit in Infrastructure (Mailpit in local dev);
/// a failing send throws and the worker applies the retry policy.
/// </summary>
public interface INotificationEmailSender
{
    Task SendAsync(string toEmail, EmailContent email, CancellationToken cancellationToken);
}

/// <summary>
/// Real-time push port (SignalR in Infrastructure). Best-effort by design: a disconnected user still has the
/// persisted notification; pushes just make the center update live.
/// </summary>
public interface INotificationRealTimePush
{
    /// <summary>Pushes a freshly created notification and its resulting unread count to the user's clients.</summary>
    Task PushNotificationAsync(
        Guid userId,
        NotificationDto notification,
        int unreadCount,
        CancellationToken cancellationToken
    );

    /// <summary>Pushes just the unread count (e.g. after mark-all-read).</summary>
    Task PushUnreadCountAsync(Guid userId, int unreadCount, CancellationToken cancellationToken);
}

/// <summary>An in-app notification as served by REST and the SignalR hub (category serialized as its name).</summary>
public sealed record NotificationDto(
    Guid Id,
    string Type,
    NotificationCategory Category,
    string Title,
    string Body,
    string? Data,
    DateTimeOffset? ReadAt,
    DateTimeOffset CreatedAt
);

/// <summary>One category/channel preference pair as stored and exchanged by the preferences endpoints.</summary>
public sealed record NotificationPreferenceItem(NotificationCategory Category, bool EmailEnabled, bool InAppEnabled);

public static class NotificationsCacheTags
{
    /// <summary>Notification-center reads; invalidated whenever a notification or preference changes.</summary>
    public const string Notifications = "notifications";
}
