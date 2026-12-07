using CoinBucket.BuildingBlocks.Application.Abstractions;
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

/// <summary>Approves one manual-review verification (KYC-004). Reason is mandatory and audited.</summary>
public sealed record ApproveVerificationCommand(
    Guid VerificationId,
    Guid ReviewerId,
    string Reason,
    string? Note = null,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand;

/// <summary>Rejects one manual-review verification; resubmission may be allowed (KYC-004).</summary>
public sealed record RejectVerificationCommand(
    Guid VerificationId,
    Guid ReviewerId,
    string Reason,
    bool AllowResubmission,
    string? Note = null,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand;

internal sealed class ApproveVerificationValidator : AbstractValidator<ApproveVerificationCommand>
{
    public ApproveVerificationValidator()
    {
        RuleFor(c => c.VerificationId).NotEmpty();
        RuleFor(c => c.ReviewerId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().Length(10, 500);
        RuleFor(c => c.Note).MaximumLength(ReviewNote.NoteMaxLength);
    }
}

internal sealed class RejectVerificationValidator : AbstractValidator<RejectVerificationCommand>
{
    public RejectVerificationValidator()
    {
        RuleFor(c => c.VerificationId).NotEmpty();
        RuleFor(c => c.ReviewerId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().Length(10, 500);
        RuleFor(c => c.Note).MaximumLength(ReviewNote.NoteMaxLength);
    }
}

internal sealed class ApproveVerificationHandler(
    IKycDbContext db,
    KycStatusChanger statusChanger,
    KycRecheckOptions recheckOptions,
    TimeProvider timeProvider
) : ICommandHandler<ApproveVerificationCommand>
{
    public async Task<Result> Handle(ApproveVerificationCommand command, CancellationToken cancellationToken)
    {
        var loaded = await LoadAsync(db, command.VerificationId, command.ReviewerId, cancellationToken);
        if (loaded.IsFailure)
        {
            return loaded;
        }

        var verification = loaded.Value;
        var now = timeProvider.GetUtcNow();
        verification.AssignReviewer(command.ReviewerId, now);
        AddNote(db, verification, command.ReviewerId, command.Note, now);

        return await statusChanger.TransitionAsync(
            verification,
            VerificationStatus.Approved,
            new KycActor(AuditActorType.Admin, command.ReviewerId),
            command.Reason,
            now + recheckOptions.ValidityFor(verification.TargetTier),
            command.IpAddress,
            command.UserAgent,
            cancellationToken
        );
    }

    internal static async Task<Result<KycVerification>> LoadAsync(
        IKycDbContext db,
        Guid verificationId,
        Guid reviewerId,
        CancellationToken cancellationToken
    )
    {
        var verification = await db.Verifications.SingleOrDefaultAsync(
            v => v.Id == verificationId,
            cancellationToken
        );
        if (verification is null)
        {
            return KycErrors.VerificationNotFound;
        }

        if (verification.UserId == reviewerId)
        {
            return KycErrors.CannotReviewOwnApplication;
        }

        return verification.Status is VerificationStatus.Pending or VerificationStatus.InReview
            ? verification
            : KycErrors.InvalidStatusTransition;
    }

    internal static void AddNote(
        IKycDbContext db,
        KycVerification verification,
        Guid authorId,
        string? note,
        DateTimeOffset now
    )
    {
        if (!string.IsNullOrWhiteSpace(note))
        {
            db.ReviewNotes.Add(ReviewNote.Create(verification.Id, authorId, note, now));
        }
    }
}

internal sealed class RejectVerificationHandler(
    IKycDbContext db,
    KycStatusChanger statusChanger,
    TimeProvider timeProvider
) : ICommandHandler<RejectVerificationCommand>
{
    public async Task<Result> Handle(RejectVerificationCommand command, CancellationToken cancellationToken)
    {
        var loaded = await ApproveVerificationHandler.LoadAsync(
            db,
            command.VerificationId,
            command.ReviewerId,
            cancellationToken
        );
        if (loaded.IsFailure)
        {
            return loaded;
        }

        var verification = loaded.Value;
        var now = timeProvider.GetUtcNow();
        verification.AssignReviewer(command.ReviewerId, now);
        ApproveVerificationHandler.AddNote(db, verification, command.ReviewerId, command.Note, now);

        var next = command.AllowResubmission
            ? VerificationStatus.ResubmissionRequested
            : VerificationStatus.Rejected;

        return await statusChanger.TransitionAsync(
            verification,
            next,
            new KycActor(AuditActorType.Admin, command.ReviewerId),
            command.Reason,
            cancellationToken: cancellationToken
        );
    }
}
