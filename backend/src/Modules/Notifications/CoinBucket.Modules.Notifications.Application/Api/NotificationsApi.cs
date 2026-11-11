using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Application.Notifications;
using CoinBucket.Modules.Notifications.Contracts;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Notifications.Application.Api;

using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Preferences;

/// <summary>
/// In-process implementation of the module's public API (NTF-001). Other modules deliver notifications
/// exclusively through <see cref="INotificationsApi"/> or integration events — never by formatting emails
/// themselves. Failures are logged here rather than thrown: enqueueing must never break the caller's flow.
/// </summary>
internal sealed partial class NotificationsApi(
    ICommandHandler<EnqueueEmailCommand> enqueueEmail,
    ICommandHandler<NotifyUserCommand> notifyUser,
    ILogger<NotificationsApi> logger
) : INotificationsApi
{
    public async Task SendEmailAsync(EmailNotificationRequest request, CancellationToken cancellationToken = default)
    {
        var command = new EnqueueEmailCommand(
            request.UserId,
            request.ToEmail,
            (NotificationCategory)(int)request.Category,
            (EmailTemplate)(int)request.Template,
            request.Locale,
            request.DisplayName,
            request.Title,
            request.Body,
            request.ActionUrl,
            request.AntiPhishingCode
        );

        var result = await enqueueEmail.Handle(command, cancellationToken);
        if (result.IsFailure)
        {
            LogEmailRejected(logger, result.Error.Code, request.Template.ToString());
        }
    }

    public async Task NotifyUserAsync(UserNotificationRequest request, CancellationToken cancellationToken = default)
    {
        var command = new NotifyUserCommand(
            request.UserId,
            request.Type,
            (NotificationCategory)(int)request.Category,
            request.Title,
            request.Body,
            request.Data
        );

        var result = await notifyUser.Handle(command, cancellationToken);
        if (result.IsFailure)
        {
            LogUserNotificationRejected(logger, result.Error.Code, request.Type);
        }
    }

    // No recipient addresses or bodies in the log, only stable error codes.
    [LoggerMessage(
        EventId = 2451,
        Level = LogLevel.Warning,
        Message = "Email enqueue rejected ({ErrorCode}) for template {Template}"
    )]
    private static partial void LogEmailRejected(ILogger logger, string errorCode, string template);

    [LoggerMessage(
        EventId = 2452,
        Level = LogLevel.Warning,
        Message = "User notification rejected ({ErrorCode}) for type {Type}"
    )]
    private static partial void LogUserNotificationRejected(ILogger logger, string errorCode, string type);
}
