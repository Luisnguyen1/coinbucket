using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Domain;
using CoinBucket.Modules.Ledger.Domain.Adjustments;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Admin;

public sealed record RejectAdjustmentCommand(
    Guid AdjustmentId,
    Guid DecidedBy,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<AdjustmentDto>;

internal sealed class RejectAdjustmentValidator : AbstractValidator<RejectAdjustmentCommand>
{
    public RejectAdjustmentValidator()
    {
        RuleFor(c => c.AdjustmentId).NotEmpty();
        RuleFor(c => c.DecidedBy).NotEmpty();
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>Rejects a Pending adjustment (checker). No money moves; the rejection is audited.</summary>
internal sealed class RejectAdjustmentHandler(ILedgerDbContext db, TimeProvider timeProvider, IAuditLog auditLog)
    : ICommandHandler<RejectAdjustmentCommand, AdjustmentDto>
{
    public async Task<Result<AdjustmentDto>> Handle(
        RejectAdjustmentCommand command,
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

        adjustment.Reject(command.DecidedBy, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Ledger.AdjustmentRejected",
                AuditActorType.Admin,
                command.DecidedBy,
                "Adjustment",
                adjustment.Id,
                command.IpAddress,
                command.UserAgent,
                null,
                "{\"status\":\"rejected\"}"
            ),
            cancellationToken
        );

        return adjustment.ToDto();
    }
}
