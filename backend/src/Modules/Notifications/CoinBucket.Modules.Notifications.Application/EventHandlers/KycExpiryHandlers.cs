using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Domain.Preferences;
using CoinBucket.Modules.Notifications.Domain.Emails;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Notifications.Application.EventHandlers;

/// <summary>KYC expiry reminders and downgrades (KYC-005). Email only; no documents, no raw provider data.</summary>
internal sealed partial class KycExpiryHandlers(
    ICommandHandler<EnqueueEmailCommand> enqueue,
    IIdentityApi identityApi,
    ILogger<KycExpiryHandlers> logger
)
    : IIntegrationEventHandler<KycVerificationExpiringIntegrationEvent>,
        IIntegrationEventHandler<KycTierChangedIntegrationEvent>
{
    public async Task Handle(KycVerificationExpiringIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var recipient = await identityApi.GetEmailRecipientAsync(integrationEvent.UserId, cancellationToken);
        if (recipient is null)
        {
            LogMissingRecipient(logger, integrationEvent.UserId);
            return;
        }

        var title = $"Tier {(int)integrationEvent.Tier} expires in {integrationEvent.DaysLeft} day(s)";
        var body =
            $"Your Tier {(int)integrationEvent.Tier} verification expires on {integrationEvent.ExpiresAt:yyyy-MM-dd}. Re-verify to keep your limits.";

        await enqueue.Handle(
            new EnqueueEmailCommand(
                integrationEvent.UserId,
                recipient.Email,
                NotificationCategory.Account,
                EmailTemplate.KycExpiring,
                "",
                recipient.DisplayName,
                title,
                body,
                null,
                recipient.AntiPhishingCode
            ),
            cancellationToken
        );
    }

    public async Task Handle(KycTierChangedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (!string.Equals(integrationEvent.Reason, "expired", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var recipient = await identityApi.GetEmailRecipientAsync(integrationEvent.UserId, cancellationToken);
        if (recipient is null)
        {
            LogMissingRecipient(logger, integrationEvent.UserId);
            return;
        }

        var title = $"Tier {(int)integrationEvent.PreviousTier} expired";
        var body =
            $"Your KYC tier changed from Tier {(int)integrationEvent.PreviousTier} to Tier {(int)integrationEvent.NewTier} because the verification expired. Re-verify to restore your limits.";

        await enqueue.Handle(
            new EnqueueEmailCommand(
                integrationEvent.UserId,
                recipient.Email,
                NotificationCategory.Account,
                EmailTemplate.KycExpired,
                "",
                recipient.DisplayName,
                title,
                body,
                null,
                recipient.AntiPhishingCode
            ),
            cancellationToken
        );
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping KYC expiry email because no Identity recipient was found for user {UserId}")]
    private static partial void LogMissingRecipient(ILogger logger, Guid userId);
}
