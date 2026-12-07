using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Kyc.Application.EventHandlers;

/// <summary>Creates the Tier-0 applicant when an account is registered (KYC-001). Idempotent.</summary>
internal sealed partial class UserRegisteredHandler(
    IKycDbContext db,
    TimeProvider timeProvider,
    ILogger<UserRegisteredHandler> logger
) : IIntegrationEventHandler<UserRegisteredIntegrationEvent>
{
    public async Task Handle(UserRegisteredIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        if (await db.Applicants.AnyAsync(a => a.UserId == integrationEvent.UserId, cancellationToken))
        {
            return;
        }

        db.Applicants.Add(KycApplicant.Create(integrationEvent.UserId, timeProvider.GetUtcNow()));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent handler inserted first; the unique user_id index keeps one row.
            LogAlreadyCreated(logger, integrationEvent.UserId);
        }
    }

    [LoggerMessage(Level = LogLevel.Debug, Message = "KYC applicant for user {UserId} already exists")]
    private static partial void LogAlreadyCreated(ILogger logger, Guid userId);
}
