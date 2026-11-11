using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using CoinBucket.Modules.Kyc.Domain.Reviews;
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
/// applicant; profile + review transition together, the decision is audited and a
/// <see cref="KycStatusChangedIntegrationEvent"/> is published so Notifications can inform the user.
/// </summary>
internal sealed class DecideKycReviewHandler(
    IKycDbContext db,
    KycRecheckOptions recheckOptions,
    IAuditLog auditLog,
    IEventBus eventBus,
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

        var profile = await db.KycProfiles.SingleOrDefaultAsync(p => p.UserId == review.UserId, cancellationToken);
        if (profile is null || profile.Status != KycStatus.InReview)
        {
            // The profile moved on (e.g. a late provider webhook decided it): the review is stale.
            return KycErrors.InvalidTransition;
        }

        var before = profile.Status.ToWireForm();
        var now = timeProvider.GetUtcNow();
        var approve = command.Decision == "approve";

        if (approve)
        {
            profile.Approve(now, recheckOptions.Validity, command.DecidedBy);
            review.Approve(command.DecidedBy, command.Reason, now);
        }
        else
        {
            profile.Reject(now, command.Reason!, command.DecidedBy);
            review.Reject(command.DecidedBy, command.Reason, now);
        }

        await db.SaveChangesAsync(cancellationToken);

        var after = profile.Status.ToWireForm();
        await auditLog.AppendAsync(
            new AuditEntryInput(
                approve ? "Kyc.ReviewApproved" : "Kyc.ReviewRejected",
                AuditActorType.Admin,
                command.DecidedBy,
                "KycProfile",
                review.UserId,
                command.IpAddress,
                command.UserAgent,
                $"{{\"status\":\"{before}\",\"tier\":{(int)profile.Tier}}}",
                $"{{\"status\":\"{after}\",\"tier\":{(int)profile.Tier},\"reason\":\"{Escape(command.Reason)}\"}}"
            ),
            cancellationToken
        );

        await eventBus.PublishAsync(
            new KycStatusChangedIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                review.UserId,
                (int)profile.Tier,
                after,
                command.Reason
            ),
            cancellationToken
        );

        return Result.Success();
    }

    private static string Escape(string? value) => (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
}
