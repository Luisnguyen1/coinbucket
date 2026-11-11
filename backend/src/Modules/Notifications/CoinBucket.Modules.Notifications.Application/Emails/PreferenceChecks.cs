using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Emails;

/// <summary>Shared preference reads used by both the enqueue paths and the outbox worker at send time.</summary>
internal static class PreferenceChecks
{
    /// <summary>
    /// True when the user may receive on the channel. Missing rows mean "enabled" (default true); the Security
    /// category is always enabled regardless of stored booleans (NTF-003).
    /// </summary>
    public static async Task<bool> IsChannelEnabledAsync(
        INotificationsDbContext db,
        Guid userId,
        NotificationCategory category,
        NotificationChannel channel,
        CancellationToken cancellationToken
    )
    {
        if (NotificationCategoryRules.IsLocked(category))
        {
            return true;
        }

        var preferences = db
            .NotificationPreferences.AsNoTracking()
            .Where(p => p.UserId == userId && p.Category == category);

        // Nullable projection: no stored row must read as "enabled" (default true), and SingleOrDefault
        // on a non-nullable bool projection would return false for the empty case.
        IQueryable<bool?> enabled =
            channel == NotificationChannel.Email
                ? preferences.Select(p => (bool?)p.EmailEnabled)
                : preferences.Select(p => (bool?)p.InAppEnabled);

        return await enabled.SingleOrDefaultAsync(cancellationToken) ?? true;
    }
}
