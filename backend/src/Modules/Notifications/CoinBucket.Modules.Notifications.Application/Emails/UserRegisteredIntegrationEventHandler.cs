using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Domain.Emails;
using CoinBucket.Modules.Notifications.Domain.Preferences;

namespace CoinBucket.Modules.Notifications.Application.Emails;

/// <summary>
/// Sends the welcome email when a new user registers (NTF-001). Locale comes from the user's Identity
/// preferences at enqueue time and defaults to Vietnamese; the template itself is rendered at send time.
/// The verification email is NOT sent here — Identity keeps its own auth-critical emails by design.
/// </summary>
internal sealed class UserRegisteredIntegrationEventHandler(ICommandHandler<EnqueueEmailCommand> enqueueEmail)
    : IIntegrationEventHandler<UserRegisteredIntegrationEvent>
{
    public Task Handle(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken) =>
        enqueueEmail.Handle(
            new EnqueueEmailCommand(
                UserId: integrationEvent.UserId,
                ToEmail: integrationEvent.Email,
                Category: NotificationCategory.Account,
                Template: EmailTemplate.Welcome,
                Locale: "", // resolved from Identity preferences inside the handler (default "vi")
                DisplayName: "",
                Title: null,
                Body: null,
                ActionUrl: null,
                AntiPhishingCode: null
            ),
            cancellationToken
        );
}
