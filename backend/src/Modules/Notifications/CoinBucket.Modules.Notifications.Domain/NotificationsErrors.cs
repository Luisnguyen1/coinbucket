using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Notifications.Domain;

public static class NotificationsErrors
{
    /// <summary>Security notifications are forced on for both channels and cannot be disabled (NTF-003).</summary>
    public static readonly Error SecurityNotificationsRequired = new(
        "Ntf.SecurityNotificationsRequired",
        "Security notifications cannot be disabled on any channel.",
        ErrorType.Validation
    );

    public static Error NotificationNotFound(Guid id) =>
        Error.NotFound("Ntf.NotificationNotFound", $"Notification '{id}' was not found.");
}
