using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Domain;
using CoinBucket.Modules.Ledger.Domain.Adjustments;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Admin;

public sealed record CreateAdjustmentCommand(
    Guid CreatedBy,
    Guid TargetUserId,
    string AssetCode,
    string Amount,
    string Reason,
    string TicketRef,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<AdjustmentDto>;

internal sealed class CreateAdjustmentValidator : AbstractValidator<CreateAdjustmentCommand>
{
    public CreateAdjustmentValidator()
    {
        RuleFor(c => c.CreatedBy).NotEmpty();
        RuleFor(c => c.TargetUserId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(Adjustment.ReasonMaxLength);
        RuleFor(c => c.TicketRef).NotEmpty().MaximumLength(Adjustment.TicketRefMaxLength);
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);

        RuleFor(c => c.AssetCode)
            .NotEmpty()
            .Matches("^[A-Z0-9]{2,8}$")
            .WithMessage("Asset codes are 2-8 uppercase letters/digits.");

        RuleFor(c => c.Amount)
            .NotEmpty()
            .Must(BeNonZeroDecimal)
            .WithMessage("Amount must be a non-zero decimal number.")
            .Must(BeWithinLedgerScale)
            .WithMessage("Amount supports at most 18 decimal places.");
    }

    private static bool BeNonZeroDecimal(string amount) =>
        decimal.TryParse(amount, System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed != 0m;

    private static bool BeWithinLedgerScale(string amount) =>
        !decimal.TryParse(amount, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
        || decimal.Round(parsed, 18) == parsed;
}

/// <summary>
/// Creates a Pending adjustment (LED-004 maker). Does NOT move money — that happens on approval by
/// a different staff member (checker). Creation is audited through the shared IAuditLog.
/// </summary>
internal sealed class CreateAdjustmentHandler(ILedgerDbContext db, TimeProvider timeProvider, IAuditLog auditLog)
    : ICommandHandler<CreateAdjustmentCommand, AdjustmentDto>
{
    public async Task<Result<AdjustmentDto>> Handle(
        CreateAdjustmentCommand command,
        CancellationToken cancellationToken
    )
    {
        var assetCode = Domain.Assets.Asset.Normalize(command.AssetCode);
        var assetExists = await db.Assets.AsNoTracking().AnyAsync(a => a.Code == assetCode, cancellationToken);
        if (!assetExists)
        {
            return LedgerErrors.AssetNotFound;
        }

        var amount = decimal.Parse(command.Amount, System.Globalization.CultureInfo.InvariantCulture);

        var adjustment = Adjustment.Create(
            Guid.CreateVersion7(),
            command.TargetUserId,
            assetCode,
            amount,
            command.Reason,
            command.TicketRef,
            command.CreatedBy,
            timeProvider.GetUtcNow()
        );
        db.Adjustments.Add(adjustment);
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Ledger.AdjustmentCreated",
                AuditActorType.Admin,
                command.CreatedBy,
                "Adjustment",
                adjustment.Id,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"targetUserId\":\"{adjustment.TargetUserId}\",\"asset\":\"{adjustment.AssetCode}\""
                    + $",\"amount\":\"{command.Amount}\",\"ticketRef\":\"{adjustment.TicketRef}\"}}"
            ),
            cancellationToken
        );

        return adjustment.ToDto();
    }
}
