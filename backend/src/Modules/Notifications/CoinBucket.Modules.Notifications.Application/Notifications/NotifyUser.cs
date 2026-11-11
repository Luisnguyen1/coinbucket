using System.Text.RegularExpressions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Domain.Notifications;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Notifications.Application.Notifications;

/// <summary>
/// Creates an in-app notification (NTF-002). Title/body are stored already localized (the caller localizes);
/// the row is persisted first, then pushed to the user's clients best-effort.
/// </summary>
public sealed record NotifyUserCommand(
    Guid UserId,
    string Type,
    NotificationCategory Category,
    string Title,
    string Body,
    string? Data = null
) : ICommand;

internal sealed partial class NotifyUserValidator : AbstractValidator<NotifyUserCommand>
{
    private static readonly Regex TypePattern = CompiledRegex();

    public NotifyUserValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Type)
            .NotEmpty()
            .MaximumLength(Notification.TypeMaxLength)
            .Must(t => TypePattern.IsMatch(t))
            .WithMessage("Type must be lowercase dot-separated words, e.g. 'welcome', 'trade.fill', 'price.alert'.");
        RuleFor(c => c.Category).IsInEnum();
        RuleFor(c => c.Title).NotEmpty().MaximumLength(Notification.TitleMaxLength);
        RuleFor(c => c.Body).NotEmpty().MaximumLength(Notification.BodyMaxLength);
        RuleFor(c => c.Data)
            .MaximumLength(Notification.DataMaxLength)
            .Must(d => d is null || d.TrimStart().StartsWith('{') || d.TrimStart().StartsWith('['))
            .WithMessage("Data must be a JSON object or array.");
    }

    [GeneratedRegex("^[a-z0-9][a-z0-9.-]{0,63}$")]
    private static partial Regex CompiledRegex();
}

internal sealed class NotifyUserHandler(
    INotificationsDbContext db,
    INotificationRealTimePush push,
    TimeProvider timeProvider
) : ICommandHandler<NotifyUserCommand>
{
    public async Task<Result> Handle(NotifyUserCommand command, CancellationToken cancellationToken)
    {
        // NTF-003: in-app opt-out is respected by the sender; Security is always delivered.
        if (
            !await PreferenceChecks.IsChannelEnabledAsync(
                db,
                command.UserId,
                command.Category,
                NotificationChannel.InApp,
                cancellationToken
            )
        )
        {
            return Result.Success();
        }

        var notification = new Notification(
            command.UserId,
            command.Type,
            command.Category,
            command.Title,
            command.Body,
            command.Data,
            timeProvider.GetUtcNow()
        );
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(cancellationToken);

        var unreadCount = await db
            .Notifications.AsNoTracking()
            .CountAsync(n => n.UserId == command.UserId && n.ReadAt == null, cancellationToken);

        // Outbox-style delivery: the notification is already durable; the push is best-effort.
        await push.PushNotificationAsync(
            command.UserId,
            new NotificationDto(
                notification.Id,
                notification.Type,
                notification.Category,
                notification.Title,
                notification.Body,
                notification.Data,
                notification.ReadAt,
                notification.CreatedAt
            ),
            unreadCount,
            cancellationToken
        );

        return Result.Success();
    }
}
