using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Notifications.Contracts;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain;
using CoinBucket.Modules.Wallet.Domain.Withdrawals;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Withdrawals;

public sealed record ApproveWithdrawalCommand(
    Guid WithdrawalId,
    Guid AdminId,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<WithdrawalDto>;

internal sealed class ApproveWithdrawalValidator : AbstractValidator<ApproveWithdrawalCommand>
{
    public ApproveWithdrawalValidator()
    {
        RuleFor(c => c.WithdrawalId).NotEmpty();
        RuleFor(c => c.AdminId).NotEmpty();
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Review approval (CUS-006). Above the risk threshold two DISTINCT admins must approve: the first
/// moves PendingReview → AwaitingSecondApproval, the second → Approved (the broadcast worker picks the
/// withdrawal up from there, CUS-007). Every decision is audited and the user notified.
/// </summary>
internal sealed class ApproveWithdrawalHandler(
    IWalletDbContext db,
    INotificationsApi notifications,
    TimeProvider timeProvider,
    IAuditLog auditLog
) : ICommandHandler<ApproveWithdrawalCommand, WithdrawalDto>
{
    public async Task<Result<WithdrawalDto>> Handle(
        ApproveWithdrawalCommand command,
        CancellationToken cancellationToken
    )
    {
        var withdrawal = await db
            .Withdrawals.Where(w => w.Id == command.WithdrawalId)
            .SingleOrDefaultAsync(cancellationToken);
        if (withdrawal is null)
        {
            return WalletErrors.WithdrawalNotFound;
        }

        if (!withdrawal.IsAwaitingDecision)
        {
            return WalletErrors.WithdrawalAlreadyDecided;
        }

        if (!withdrawal.CanBeApprovedBy(command.AdminId))
        {
            return WalletErrors.DuplicateApprover;
        }

        withdrawal.Approve(command.AdminId, timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);

        await AuditAsync(command, withdrawal, cancellationToken);

        await notifications.NotifyUserAsync(
            new UserNotificationRequest(
                withdrawal.UserId,
                Type: "wallet.withdrawal.approved",
                Category: NotificationCategory.Security,
                Title: "Withdrawal approved",
                Body: withdrawal.Status == WithdrawalStatus.AwaitingSecondApproval
                    ? $"Your {withdrawal.Amount:0.##########} {withdrawal.AssetCode} withdrawal on {withdrawal.NetworkCode} received its first approval and is awaiting final approval."
                    : $"Your {withdrawal.Amount:0.##########} {withdrawal.AssetCode} withdrawal on {withdrawal.NetworkCode} was fully approved and is being broadcast."
            ),
            cancellationToken
        );

        return CreateWithdrawalHandler.ToDto(withdrawal);
    }

    private Task AuditAsync(
        ApproveWithdrawalCommand command,
        Withdrawal withdrawal,
        CancellationToken cancellationToken
    ) =>
        auditLog.AppendAsync(
            new AuditEntryInput(
                "Wallet.WithdrawalApproved",
                AuditActorType.Admin,
                command.AdminId,
                "Withdrawal",
                withdrawal.Id,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"status\":\"{withdrawal.Status}\",\"firstApprovedBy\":\"{withdrawal.FirstApprovedBy}\",\"secondApprovedBy\":\"{withdrawal.SecondApprovedBy}\"}}"
            ),
            cancellationToken
        );
}

public sealed record RejectWithdrawalCommand(
    Guid WithdrawalId,
    Guid AdminId,
    string Reason,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<WithdrawalDto>;

internal sealed class RejectWithdrawalValidator : AbstractValidator<RejectWithdrawalCommand>
{
    public RejectWithdrawalValidator()
    {
        RuleFor(c => c.WithdrawalId).NotEmpty();
        RuleFor(c => c.AdminId).NotEmpty();
        RuleFor(c => c.Reason).NotEmpty().MaximumLength(Withdrawal.RejectionReasonMaxLength);
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }
}

/// <summary>
/// Review rejection (CUS-006): unlocks the full deduction (amount + fee) back to the user's Available
/// balance — idempotent by the ledger's lock reference — marks the withdrawal Rejected, audits the
/// decision and notifies the user.
/// </summary>
internal sealed class RejectWithdrawalHandler(
    IWalletDbContext db,
    ILedgerApi ledger,
    INotificationsApi notifications,
    TimeProvider timeProvider,
    IAuditLog auditLog
) : ICommandHandler<RejectWithdrawalCommand, WithdrawalDto>
{
    public async Task<Result<WithdrawalDto>> Handle(
        RejectWithdrawalCommand command,
        CancellationToken cancellationToken
    )
    {
        var withdrawal = await db
            .Withdrawals.Where(w => w.Id == command.WithdrawalId)
            .SingleOrDefaultAsync(cancellationToken);
        if (withdrawal is null)
        {
            return WalletErrors.WithdrawalNotFound;
        }

        if (!withdrawal.IsAwaitingDecision)
        {
            return WalletErrors.WithdrawalAlreadyDecided;
        }

        var unlocked = await ledger.UnlockFundsAsync(
            withdrawal.UserId,
            withdrawal.AssetCode,
            amount: null, // release everything locked for this withdrawal reference
            referenceType: "Withdrawal",
            referenceId: withdrawal.Id,
            cancellationToken
        );
        if (unlocked.IsFailure)
        {
            return Result.Failure<WithdrawalDto>(unlocked.Error);
        }

        withdrawal.Reject(command.AdminId, timeProvider.GetUtcNow(), command.Reason);
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Wallet.WithdrawalRejected",
                AuditActorType.Admin,
                command.AdminId,
                "Withdrawal",
                withdrawal.Id,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"status\":\"{withdrawal.Status}\",\"reason\":\"{command.Reason.Replace("\"", "\\\"")}\"}}"
            ),
            cancellationToken
        );

        await notifications.NotifyUserAsync(
            new UserNotificationRequest(
                withdrawal.UserId,
                Type: "wallet.withdrawal.rejected",
                Category: NotificationCategory.Security,
                Title: "Withdrawal rejected",
                Body: $"Your {withdrawal.Amount:0.##########} {withdrawal.AssetCode} withdrawal on {withdrawal.NetworkCode} was rejected: {command.Reason}. The funds are back in your available balance."
            ),
            cancellationToken
        );

        return CreateWithdrawalHandler.ToDto(withdrawal);
    }
}
