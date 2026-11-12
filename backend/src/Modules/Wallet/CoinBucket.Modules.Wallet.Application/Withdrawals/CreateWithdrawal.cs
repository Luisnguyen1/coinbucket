using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Notifications.Contracts;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain;
using CoinBucket.Modules.Wallet.Domain.Withdrawals;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Withdrawals;

public sealed record CreateWithdrawalCommand(
    Guid UserId,
    string Network,
    string AssetCode,
    string Amount,
    string Address,
    string? Memo = null,
    string? IpAddress = null,
    string? UserAgent = null
) : ICommand<WithdrawalDto>;

internal sealed class CreateWithdrawalValidator : AbstractValidator<CreateWithdrawalCommand>
{
    public CreateWithdrawalValidator()
    {
        RuleFor(c => c.UserId).NotEmpty();
        RuleFor(c => c.Network)
            .NotEmpty()
            .Matches("^[A-Za-z0-9]{2,16}$")
            .WithMessage("Network codes are 2-16 letters/digits.");
        RuleFor(c => c.AssetCode)
            .NotEmpty()
            .Matches("^[A-Za-z0-9]{2,8}$")
            .WithMessage("Asset codes are 2-8 letters/digits.");
        RuleFor(c => c.Amount)
            .NotEmpty()
            .Must(BePositiveDecimal)
            .WithMessage("Amount must be a positive decimal number.")
            .Must(BeWithinScale)
            .WithMessage("Amount supports at most 18 decimal places.");
        RuleFor(c => c.Address).NotEmpty().MaximumLength(Withdrawal.AddressMaxLength);
        RuleFor(c => c.Memo).MaximumLength(Withdrawal.MemoMaxLength);
        RuleFor(c => c.IpAddress).MaximumLength(64);
        RuleFor(c => c.UserAgent).MaximumLength(512);
    }

    private static bool BePositiveDecimal(string amount) =>
        decimal.TryParse(amount, System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed > 0m;

    private static bool BeWithinScale(string amount) =>
        !decimal.TryParse(amount, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
        || decimal.Round(parsed, 18) == parsed;
}

/// <summary>
/// Withdrawal request flow (CUS-005): validate network/asset enablement and the minimum amount,
/// check the KYC tier caps (a denial propagates the Kyc error code, e.g. Kyc.LimitExceeded), then
/// lock amount + network fee from the user's Available balance. Risk banding (CUS-006): below
/// <see cref="WithdrawalRiskSettings.AutoApproveBelowUsd"/> the withdrawal is created Approved;
/// at or above it, two distinct admins must approve. Audited and the user is notified.
/// </summary>
internal sealed class CreateWithdrawalHandler(
    IWalletDbContext db,
    ILedgerApi ledger,
    IKycApi kyc,
    INotificationsApi notifications,
    IUsdPriceSource prices,
    WithdrawalRiskSettings risk,
    TimeProvider timeProvider,
    IAuditLog auditLog
) : ICommandHandler<CreateWithdrawalCommand, WithdrawalDto>
{
    public async Task<Result<WithdrawalDto>> Handle(
        CreateWithdrawalCommand command,
        CancellationToken cancellationToken
    )
    {
        var networkCode = Domain.Networks.Network.Normalize(command.Network);
        var assetCode = command.AssetCode.Trim().ToUpperInvariant();
        var amount = decimal.Parse(command.Amount, System.Globalization.CultureInfo.InvariantCulture);

        var config = await db
            .AssetNetworks.AsNoTracking()
            .Where(an => an.NetworkCode == networkCode && an.AssetCode == assetCode)
            .Join(
                db.Networks.AsNoTracking().Where(n => n.IsActive),
                an => an.NetworkCode,
                n => n.Code,
                (an, n) =>
                    new
                    {
                        an.WithdrawEnabled,
                        AssetWithdrawEnabled = an.WithdrawEnabled,
                        n.WithdrawFee,
                        n.MinWithdrawAmount,
                    }
            )
            .SingleOrDefaultAsync(cancellationToken);
        if (config is null)
        {
            var networkExists = await db
                .Networks.AsNoTracking()
                .AnyAsync(n => n.Code == networkCode, cancellationToken);
            return networkExists ? WalletErrors.AssetNotOnNetwork : WalletErrors.NetworkNotFound;
        }

        if (!config.WithdrawEnabled || !config.AssetWithdrawEnabled)
        {
            return WalletErrors.WithdrawalsDisabled;
        }

        if (amount < config.MinWithdrawAmount)
        {
            return WalletErrors.AmountBelowMinimum;
        }

        var price = prices.GetUsdPrice(assetCode);
        if (price is null)
        {
            return WalletErrors.UsdPriceMissing;
        }

        var amountUsd = decimal.Round(amount * price.Value, 2);

        var limits = await kyc.CheckLimitsAsync(command.UserId, "withdraw", amountUsd, cancellationToken);
        if (!limits.Allowed)
        {
            return Error.Forbidden(
                limits.ReasonCode ?? "Kyc.LimitExceeded",
                "The withdrawal exceeds your KYC tier's limits. Verify your identity to raise them."
            );
        }

        var withdrawal = Withdrawal.Create(
            Guid.CreateVersion7(),
            command.UserId,
            networkCode,
            assetCode,
            amount,
            config.WithdrawFee,
            command.Address.Trim(),
            command.Memo,
            amountUsd,
            requiredApprovals: amountUsd < risk.AutoApproveBelowUsd ? 1 : 2,
            timeProvider.GetUtcNow()
        );

        // Funds locked at request time (CUS-005). Idempotent by (userId, asset, withdrawal id):
        // a retried creation replays the lock instead of double-locking.
        var locked = await ledger.LockFundsAsync(
            command.UserId,
            assetCode,
            withdrawal.TotalDeduction,
            referenceType: "Withdrawal",
            referenceId: withdrawal.Id,
            cancellationToken
        );
        if (locked.IsFailure)
        {
            return Result.Failure<WithdrawalDto>(locked.Error);
        }

        db.Withdrawals.Add(withdrawal);
        await db.SaveChangesAsync(cancellationToken);

        await auditLog.AppendAsync(
            new AuditEntryInput(
                "Wallet.WithdrawalRequested",
                AuditActorType.User,
                command.UserId,
                "Withdrawal",
                withdrawal.Id,
                command.IpAddress,
                command.UserAgent,
                null,
                $"{{\"network\":\"{networkCode}\",\"asset\":\"{assetCode}\",\"amount\":{amount},\"fee\":{config.WithdrawFee},\"amountUsd\":{amountUsd},\"status\":\"{withdrawal.Status}\"}}"
            ),
            cancellationToken
        );

        await notifications.NotifyUserAsync(
            new UserNotificationRequest(
                command.UserId,
                Type: "wallet.withdrawal.requested",
                Category: NotificationCategory.Security,
                Title: "Withdrawal requested",
                Body: $"Your {amount:0.##########} {assetCode} withdrawal on {networkCode} was received"
                    + (
                        withdrawal.Status == WithdrawalStatus.Approved
                            ? " and is being processed."
                            : " and is pending review. We'll email you when it is processed."
                    )
            ),
            cancellationToken
        );

        return ToDto(withdrawal);
    }

    internal static WithdrawalDto ToDto(Withdrawal w) =>
        new(
            w.Id,
            w.NetworkCode,
            w.AssetCode,
            w.Amount,
            w.Fee,
            w.Address,
            w.Memo,
            w.AmountUsd,
            w.Status.ToString(),
            w.RequiredApprovals,
            w.FirstApprovedBy,
            w.SecondApprovedBy,
            w.TxHash,
            w.CreatedAt,
            w.BroadcastAt,
            w.ConfirmedAt,
            w.RejectedBy,
            w.RejectedAt,
            w.RejectionReason
        );
}
