using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

/// <summary>
/// Claims a manual-review item so two reviewers do not work the same case (KYC-004). A claim older than
/// the configured window can be taken over; a live claim by someone else returns 409.
/// </summary>
public sealed record ClaimReviewCommand(
    Guid VerificationId,
    Guid ReviewerId,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand;

internal sealed class ClaimReviewHandler(
    IKycDbContext db,
    IAuditLog auditLog,
    KycReviewOptions options,
    TimeProvider timeProvider
) : ICommandHandler<ClaimReviewCommand>
{
    public async Task<Result> Handle(ClaimReviewCommand command, CancellationToken cancellationToken)
    {
        var verification = await db.Verifications.SingleOrDefaultAsync(
            v => v.Id == command.VerificationId,
            cancellationToken
        );
        if (verification is null)
        {
            return KycErrors.VerificationNotFound;
        }

        if (verification.UserId == command.ReviewerId)
        {
            return KycErrors.CannotReviewOwnApplication;
        }

        if (verification.Status is not (VerificationStatus.Pending or VerificationStatus.InReview))
        {
            return KycErrors.InvalidStatusTransition;
        }

        var now = timeProvider.GetUtcNow();
        if (verification.IsClaimedByOther(command.ReviewerId, now, options.ClaimWindow))
        {
            return KycErrors.ReviewAlreadyClaimed;
        }

        var claimed = verification.Claim(command.ReviewerId, now);
        if (claimed.IsFailure)
        {
            return claimed;
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Two reviewers claimed at the same instant; the other one wins.
            return KycErrors.ReviewAlreadyClaimed;
        }

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.ReviewClaimed,
                AuditActorType.Admin,
                command.ReviewerId,
                "KycVerification",
                verification.UserId,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"verificationId\":\"{verification.Id}\",\"reviewerId\":\"{command.ReviewerId}\"}}"
            ),
            cancellationToken
        );

        return Result.Success();
    }
}
