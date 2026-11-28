using System.Security.Claims;
using CoinBucket.BuildingBlocks.Infrastructure.Observability;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Notifications.Infrastructure.RealTime;

/// <summary>Methods the server invokes on a user's connected clients. Method names are part of the public contract.</summary>
public interface INotificationsClient
{
    /// <summary>A freshly created in-app notification for the signed-in user.</summary>
    Task NotificationReceived(NotificationDto notification);

    /// <summary>The user's new unread total (after a new notification or a mark-read action).</summary>
    Task UnreadCountChanged(int unreadCount);
}

/// <summary>
/// Per-user notification feed at <c>/hubs/notifications</c> (NTF-002). Authenticated with the same JWT as the
/// REST API; the connection lands in the user's own group automatically via <see cref="Context.UserIdentifier"/>,
/// so clients never subscribe — the server addresses them with <c>Clients.User(userId)</c>.
/// </summary>
[Authorize]
public sealed class NotificationsHub(HubConnectionMetrics metrics) : Hub<INotificationsClient>
{
    public const string Path = "/hubs/notifications";

    public override async Task OnConnectedAsync()
    {
        metrics.Connected(nameof(NotificationsHub));
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        metrics.Disconnected(nameof(NotificationsHub));
        await base.OnDisconnectedAsync(exception);
    }
}

/// <summary>
/// SignalR user ids come from the "sub" claim: the API host configures JWT bearer with MapInboundClaims = false,
/// so the default provider (which looks for the mapped nameidentifier claim) would find nothing. The Market hub
/// is anonymous and unaffected. Registered with TryAdd so an existing registration always wins.
/// </summary>
internal sealed class TokenSubjectUserIdProvider : IUserIdProvider
{
    // "sub" literal on purpose: avoids taking a dependency on the JWT token handler package here.
    private const string SubjectClaim = "sub";

    public string? GetUserId(HubConnectionContext connection) =>
        connection.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? connection.User?.FindFirst(SubjectClaim)?.Value;
}

/// <summary>
/// Delivers notification pushes to a user's connected clients on any instance (Redis backplane configured by
/// the host). Best-effort: failures are logged and swallowed — the notification itself is already persisted.
/// </summary>
internal sealed partial class SignalRNotificationPush(
    IHubContext<NotificationsHub, INotificationsClient> hub,
    ILogger<SignalRNotificationPush> logger
) : INotificationRealTimePush
{
    public async Task PushNotificationAsync(
        Guid userId,
        NotificationDto notification,
        int unreadCount,
        CancellationToken cancellationToken
    )
    {
        await PushAsync(userId, client => client.NotificationReceived(notification), cancellationToken);
        await PushAsync(userId, client => client.UnreadCountChanged(unreadCount), cancellationToken);
    }

    public Task PushUnreadCountAsync(Guid userId, int unreadCount, CancellationToken cancellationToken) =>
        PushAsync(userId, client => client.UnreadCountChanged(unreadCount), cancellationToken);

    private async Task PushAsync(
        Guid userId,
        Func<INotificationsClient, Task> send,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            await send(hub.Clients.User(userId.ToString()));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogPushFailed(exception, userId);
        }
    }

    [LoggerMessage(
        EventId = 2502,
        Level = LogLevel.Warning,
        Message = "Real-time notification push failed for user {UserId}"
    )]
    private partial void LogPushFailed(Exception exception, Guid userId);
}
