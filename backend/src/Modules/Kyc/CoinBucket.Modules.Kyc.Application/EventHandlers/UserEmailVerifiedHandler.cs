using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.EventHandlers;

/// <summary>Marks the applicant's email as verified so Tier 1 becomes available (KYC-001).</summary>
internal sealed class UserEmailVerifiedHandler(IKycDbContext db, TimeProvider timeProvider)
    : IIntegrationEventHandler<UserEmailVerifiedIntegrationEvent>
{
    public async Task Handle(UserEmailVerifiedIntegrationEvent integrationEvent, CancellationToken cancellationToken)
    {
        var applicant = await db.Applicants.SingleOrDefaultAsync(
            a => a.UserId == integrationEvent.UserId,
            cancellationToken
        );

        var now = timeProvider.GetUtcNow();
        if (applicant is null)
        {
            // Verified before the Kyc applicant existed (legacy account): create it already verified.
            applicant = KycApplicant.Create(integrationEvent.UserId, now);
            db.Applicants.Add(applicant);
        }

        var result = applicant.MarkEmailVerified(now);
        if (result.IsFailure)
        {
            throw new InvalidOperationException(
                $"Failed to mark email verified for user {integrationEvent.UserId}: {result.Error.Code}"
            );
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
