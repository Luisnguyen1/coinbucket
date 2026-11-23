namespace CoinBucket.Modules.Notifications.Domain.Preferences;

/// <summary>Delivery category of a notification. Shared meaning across the email outbox, in-app center and preferences.</summary>
public enum NotificationCategory
{
    Security = 1,
    Account = 2,
    Trading = 3,
    Marketing = 4,
}

/// <summary>A delivery channel a user can opt in or out of.</summary>
public enum NotificationChannel
{
    InApp = 1,
    Email = 2,
}

public static class NotificationCategoryRules
{
    /// <summary>Every category a user can hold preferences for.</summary>
    public static readonly IReadOnlyList<NotificationCategory> All =
    [
        NotificationCategory.Security,
        NotificationCategory.Account,
        NotificationCategory.Trading,
        NotificationCategory.Marketing,
    ];

    /// <summary>
    /// Security notifications are always delivered on every channel (NTF-003): both preference booleans are
    /// locked on for the Security category, and senders bypass the preference check entirely.
    /// </summary>
    public static bool IsLocked(NotificationCategory category) => category == NotificationCategory.Security;
}

/// <summary>
/// One user's opt-in for a category on one channel. Rows are created lazily; absence means "enabled".
/// <see cref="UserId"/> references an Identity user by id only: modules never share tables across schemas.
/// </summary>
public sealed class NotificationPreference
{
    // Required by EF Core.
    private NotificationPreference() { }

    public NotificationPreference(
        Guid userId,
        NotificationCategory category,
        bool emailEnabled,
        bool inAppEnabled,
        DateTimeOffset updatedAt
    )
    {
        UserId = userId;
        Category = category;
        UpdatedAt = updatedAt;
        SetChannels(emailEnabled, inAppEnabled, updatedAt);
    }

    public Guid UserId { get; private set; }

    public NotificationCategory Category { get; private set; }

    public bool EmailEnabled { get; private set; }

    public bool InAppEnabled { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>Updates the channel booleans. Disabling Security channels is rejected at the door (Ntf.SecurityNotificationsRequired).</summary>
    public void SetChannels(bool emailEnabled, bool inAppEnabled, DateTimeOffset updatedAt)
    {
        if (NotificationCategoryRules.IsLocked(Category) && (!emailEnabled || !inAppEnabled))
        {
            throw new InvalidOperationException($"Security notification channels cannot be disabled (user {UserId}).");
        }

        EmailEnabled = emailEnabled;
        InAppEnabled = inAppEnabled;
        UpdatedAt = updatedAt;
    }
}
