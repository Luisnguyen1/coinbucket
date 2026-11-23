namespace CoinBucket.Modules.Notifications.Domain.Notifications;

using CoinBucket.Modules.Notifications.Domain.Preferences;

/// <summary>
/// One in-app notification shown in the notification center (NTF-002). Title and body are stored already
/// localized at enqueue time; <see cref="Data"/> is an optional JSON payload for UI deep-links.
/// </summary>
public sealed class Notification
{
    public const int TypeMaxLength = 64;
    public const int TitleMaxLength = 200;
    public const int BodyMaxLength = 4000;
    public const int DataMaxLength = 4000;

    // Required by EF Core.
    private Notification() { }

    public Notification(
        Guid userId,
        string type,
        NotificationCategory category,
        string title,
        string body,
        string? data,
        DateTimeOffset createdAt
    )
    {
        UserId = userId;
        Type = type;
        Category = category;
        Title = title;
        Body = body;
        Data = data;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; } = Guid.CreateVersion7();

    public Guid UserId { get; private set; }

    /// <summary>Stable dot-separated type, e.g. "welcome", "kyc.status", "trade.fill", "price.alert".</summary>
    public string Type { get; private set; } = string.Empty;

    public NotificationCategory Category { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Body { get; private set; } = string.Empty;

    /// <summary>JSON payload (jsonb column), null when the notification carries no UI data.</summary>
    public string? Data { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public bool IsUnread => ReadAt is null;

    /// <summary>Marks the notification read. Idempotent: returns false when it was already read.</summary>
    public bool MarkRead(DateTimeOffset readAt)
    {
        if (ReadAt is not null)
        {
            return false;
        }

        ReadAt = readAt;
        return true;
    }
}
