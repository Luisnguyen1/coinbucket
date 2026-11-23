using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Notifications;

/// <summary>Marks one notification read; 404 when the id is unknown or owned by someone else.</summary>
public sealed record MarkNotificationReadCommand(Guid UserId, Guid NotificationId) : ICommand;

internal sealed class MarkNotificationReadHandler(INotificationsDbContext db, TimeProvider timeProvider)
    : ICommandHandler<MarkNotificationReadCommand>
{
    public async Task<Result> Handle(MarkNotificationReadCommand command, CancellationToken cancellationToken)
    {
        var notification = await db.Notifications.SingleOrDefaultAsync(
            n => n.Id == command.NotificationId && n.UserId == command.UserId,
            cancellationToken
        );

        if (notification is null)
        {
            return NotificationsErrors.NotificationNotFound(command.NotificationId);
        }

        notification.MarkRead(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}

/// <summary>Marks every unread notification of the user read (NTF-002) and pushes UnreadCountChanged(0).</summary>
public sealed record MarkAllNotificationsReadCommand(Guid UserId) : ICommand;

internal sealed class MarkAllNotificationsReadHandler(
    INotificationsDbContext db,
    INotificationRealTimePush push,
    TimeProvider timeProvider
) : ICommandHandler<MarkAllNotificationsReadCommand>
{
    public async Task<Result> Handle(MarkAllNotificationsReadCommand command, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        await db
            .Notifications.Where(n => n.UserId == command.UserId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), cancellationToken);

        // Best-effort: connected bell icons drop to zero immediately.
        await push.PushUnreadCountAsync(command.UserId, 0, cancellationToken);

        return Result.Success();
    }
}
