using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Notifications.Application.Abstractions;
using CoinBucket.Modules.Notifications.Application.Templates;
using CoinBucket.Modules.Notifications.Application.Templates.Models;

namespace CoinBucket.Modules.Notifications.Application.Emails;

internal sealed class NewDeviceLoginIntegrationEventHandler(IEmailQueue emailQueue)
    : IIntegrationEventHandler<NewDeviceLoginIntegrationEvent>
{
    public Task Handle(NewDeviceLoginIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var request = new EmailRequest(
            integrationEvent.UserId,
            integrationEvent.Email,
            TemplateCatalog.NewDeviceLogin.Key,
            TemplateCatalog.NewDeviceLogin.Version,
            "vi",
            TemplateCatalog.NewDeviceLogin.Category.ToString(),
            new NewDeviceLoginEmailModel(
                integrationEvent.DisplayName,
                integrationEvent.DeviceName,
                integrationEvent.IpAddressMasked,
                integrationEvent.Country,
                integrationEvent.City,
                integrationEvent.NotMeUrl,
                null
            ),
            $"{integrationEvent.Id}:new-device-login"
        );

        return emailQueue.EnqueueAsync(request, cancellationToken);
    }
}
