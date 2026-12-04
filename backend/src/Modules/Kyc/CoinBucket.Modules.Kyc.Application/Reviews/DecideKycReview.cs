using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

public sealed record DecideKycReviewCommand(
    Guid ReviewId,
    Guid DecidedBy,
    string Decision,
    string? Reason,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand;

internal sealed class DecideKycReviewValidator : AbstractValidator<DecideKycReviewCommand>
{
    public DecideKycReviewValidator()
    {
        RuleFor(c => c.ReviewId).NotEmpty();
        RuleFor(c => c.DecidedBy).NotEmpty();
        RuleFor(c => c.Decision)
            .Must(d => d is "approve" or "reject")
            .WithMessage("Decision must be 'approve' or 'reject'.");
        RuleFor(c => c.Reason).MaximumLength(KycReview.NoteMaxLength);
        RuleFor(c => c.Reason)
            .NotEmpty()
            .When(c => c.Decision == "reject")
            .WithMessage("A rejection reason is required.");
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Manual decision on a provider-escalated application (KYC-004). The reviewer must differ from the
/// applicant; the review and verification transition together through <see cref="KycStatusChanger"/>,
/// which audits the change and publishes the integration events.
/// </summary>
internal sealed class DecideKycReviewHandler(
    IKycDbContext db,
    KycRecheckOptions recheckOptions,
    KycStatusChanger statusChanger,
    TimeProvider timeProvider
) : ICommandHandler<DecideKycReviewCommand>
{
    public async Task<Result> Handle(DecideKycReviewCommand command, CancellationToken cancellationToken)
    {
        var review = await db.KycReviews.SingleOrDefaultAsync(r => r.Id == command.ReviewId, cancellationToken);
        if (review is null)
        {
            return KycErrors.ReviewNotFound;
        }

        if (review.Status != KycReviewStatus.Open)
        {
            return KycErrors.ReviewAlreadyDecided;
        }

        // Separation of duties: staff cannot approve/reject their own application.
        if (review.UserId == command.DecidedBy)
        {
            return KycErrors.CannotReviewOwnApplication;
        }

        var verification = await db.Verifications.SingleOrDefaultAsync(
            v => v.Id == review.VerificationId,
            cancellationToken
        );
        if (verification is null || verification.Status != VerificationStatus.InReview)
        {
            // The verification moved on (e.g. a late provider webhook decided it): the review is stale.
            return KycErrors.InvalidStatusTransition;
        }

        var now = timeProvider.GetUtcNow();
        var approve = command.Decision == "approve";
        var actor = new KycActor(BuildingBlocks.Application.Abstractions.AuditActorType.Admin, command.DecidedBy);

        if (approve)
        {
            review.Approve(command.DecidedBy, command.Reason, now);
        }
        else
        {
            review.Reject(command.DecidedBy, command.Reason!, now);
        }

        return await statusChanger.TransitionAsync(
            verification,
            approve ? VerificationStatus.Approved : VerificationStatus.Rejected,
            actor,
            command.Reason,
            approve ? now + recheckOptions.ValidityFor(verification.TargetTier) : null,
            command.IpAddress,
            command.UserAgent,
            cancellationToken
        );
    }
}
