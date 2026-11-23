using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Domain;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Adjustments;
using CoinBucket.Modules.Ledger.Domain.Entries;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Admin;

public sealed record ApproveAdjustmentCommand(
    Guid AdjustmentId,
    Guid DecidedBy,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<AdjustmentDto>;

internal sealed class ApproveAdjustmentValidator : AbstractValidator<ApproveAdjustmentCommand>
{
    public ApproveAdjustmentValidator()
    {
        RuleFor(c => c.AdjustmentId).NotEmpty();
        RuleFor(c => c.DecidedBy).NotEmpty();
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Checker side of maker-checker (LED-004): a second staff member approves a Pending adjustment, which
/// applies one balanced entry between the system Adjustment account and the user's Available account
/// (credit adds funds; debit requires sufficient balance, otherwise the adjustment is marked Failed
/// with a reason). Idempotent via the posting key <c>adjustment:{id}</c>: if the entry committed but
/// the row update was interrupted, re-approval replays the entry instead of double-applying.
/// </summary>
internal sealed class ApproveAdjustmentHandler(
    ILedgerDbContext db,
    ILedgerPostingService posting,
    TimeProvider timeProvider,
    IAuditLog auditLog
) : ICommandHandler<ApproveAdjustmentCommand, AdjustmentDto>
{
    public async Task<Result<AdjustmentDto>> Handle(
        ApproveAdjustmentCommand command,
        CancellationToken cancellationToken
    )
    {
        var adjustment = await db
            .Adjustments.Where(a => a.Id == command.AdjustmentId)
            .SingleOrDefaultAsync(cancellationToken);
        if (adjustment is null)
        {
            return LedgerErrors.AdjustmentNotFound;
        }

        if (adjustment.Status != AdjustmentStatus.Pending)
        {
            return LedgerErrors.AdjustmentAlreadyDecided;
        }

        if (!adjustment.CanBeDecidedBy(command.DecidedBy))
        {
            return LedgerErrors.AdjustmentCreatorCannotDecide;
        }

        var posted = await posting.PostAsync(
            referenceType: "Adjustment",
            referenceId: adjustment.Id,
            actorType: EntryActorType.Admin,
            actorUserId: command.DecidedBy,
            legs:
            [
                new PostingLeg(
                    adjustment.TargetUserId,
                    AccountPurpose.Available,
                    adjustment.AssetCode,
                    adjustment.Amount
                ),
                new PostingLeg(null, AccountPurpose.Adjustment, adjustment.AssetCode, -adjustment.Amount),
            ],
            memo: $"Adjustment {adjustment.Id} ({adjustment.TicketRef}): {adjustment.Reason}",
            idempotencyKey: $"adjustment:{adjustment.Id}",
            cancellationToken
        );
        if (posted.IsFailure)
        {
            if (posted.Error.Code == LedgerErrors.InsufficientFunds.Code)
            {
                adjustment.Approve(command.DecidedBy, timeProvider.GetUtcNow());
                adjustment.MarkFailed("Insufficient available balance for a debit adjustment.");
                await db.SaveChangesAsync(cancellationToken);
                await AuditAsync(
                    command,
                    adjustment,
                    "Ledger.AdjustmentFailed",
                    $"{{\"entryError\":\"{posted.Error.Code}\"}}",
                    cancellationToken
                );
                return adjustment.ToDto();
            }

            return Result.Failure<AdjustmentDto>(posted.Error);
        }

        adjustment.Approve(command.DecidedBy, timeProvider.GetUtcNow());
        adjustment.MarkApplied(posted.Value.EntryId);
        await db.SaveChangesAsync(cancellationToken);

        await AuditAsync(
            command,
            adjustment,
            "Ledger.AdjustmentApplied",
            $"{{\"entryId\":\"{posted.Value.EntryId}\",\"replayed\":{posted.Value.Replayed.ToString().ToLowerInvariant()}}}",
            cancellationToken
        );

        return adjustment.ToDto();
    }

    private async Task AuditAsync(
        ApproveAdjustmentCommand command,
        Adjustment adjustment,
        string action,
        string afterJson,
        CancellationToken cancellationToken
    ) =>
        await auditLog.AppendAsync(
            new AuditEntryInput(
                action,
                AuditActorType.Admin,
                command.DecidedBy,
                "Adjustment",
                adjustment.Id,
                command.IpAddress,
                command.UserAgent,
                null,
                afterJson
            ),
            cancellationToken
        );
}
