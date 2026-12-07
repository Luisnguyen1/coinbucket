using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

/// <summary>Appends one reviewer note to a verification (KYC-004); notes are never edited or deleted.</summary>
public sealed record AddReviewNoteCommand(
    Guid VerificationId,
    Guid AuthorId,
    string Note,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<ReviewNoteDto>;

internal sealed class AddReviewNoteValidator : AbstractValidator<AddReviewNoteCommand>
{
    public AddReviewNoteValidator()
    {
        RuleFor(c => c.VerificationId).NotEmpty();
        RuleFor(c => c.AuthorId).NotEmpty();
        RuleFor(c => c.Note)
            .NotEmpty()
            .MaximumLength(ReviewNote.NoteMaxLength)
            .WithMessage($"A note cannot exceed {ReviewNote.NoteMaxLength} characters.");
    }
}

internal sealed class AddReviewNoteHandler(
    IKycDbContext db,
    IAuditLog auditLog,
    TimeProvider timeProvider
) : ICommandHandler<AddReviewNoteCommand, ReviewNoteDto>
{
    public async Task<Result<ReviewNoteDto>> Handle(
        AddReviewNoteCommand command,
        CancellationToken cancellationToken
    )
    {
        var verification = await db.Verifications.AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == command.VerificationId, cancellationToken);
        if (verification is null)
        {
            return KycErrors.VerificationNotFound;
        }

        var note = ReviewNote.Create(
            verification.Id,
            command.AuthorId,
            command.Note,
            timeProvider.GetUtcNow()
        );
        db.ReviewNotes.Add(note);
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.ReviewNoteAdded,
                AuditActorType.Admin,
                command.AuthorId,
                "KycVerification",
                verification.UserId,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"verificationId\":\"{verification.Id}\",\"noteId\":\"{note.Id}\"}}"
            ),
            cancellationToken
        );

        return new ReviewNoteDto(note.Id, note.AuthorId, note.Note, note.CreatedAt);
    }
}
