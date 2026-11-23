using System.Security.Cryptography;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain;
using CoinBucket.Modules.Wallet.Domain.Deposits;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Deposits;

public sealed record SimulateDepositCommand(Guid UserId, string Network, string AssetCode, string Amount)
    : ICommand<DepositDto>;

internal sealed class SimulateDepositValidator : AbstractValidator<SimulateDepositCommand>
{
    public SimulateDepositValidator()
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
    }

    private static bool BePositiveDecimal(string amount) =>
        decimal.TryParse(amount, System.Globalization.CultureInfo.InvariantCulture, out var parsed) && parsed > 0m;

    private static bool BeWithinScale(string amount) =>
        !decimal.TryParse(amount, System.Globalization.CultureInfo.InvariantCulture, out var parsed)
        || decimal.Round(parsed, 18) == parsed;
}

/// <summary>
/// Dev/demo-only (CUS-004): self-generates a pending simulated deposit for the caller. The deposit
/// confirmation worker advances it like any other: one confirmation per poll, ledger credit at the
/// required count. The endpoint is gated to Development/simulated custody by the Infrastructure layer.
/// </summary>
internal sealed class SimulateDepositHandler(IWalletDbContext db, TimeProvider timeProvider)
    : ICommandHandler<SimulateDepositCommand, DepositDto>
{
    public async Task<Result<DepositDto>> Handle(SimulateDepositCommand command, CancellationToken cancellationToken)
    {
        var networkCode = Domain.Networks.Network.Normalize(command.Network);
        var assetCode = command.AssetCode.Trim().ToUpperInvariant();

        var enabled = await db
            .AssetNetworks.AsNoTracking()
            .Where(an => an.NetworkCode == networkCode && an.AssetCode == assetCode)
            .Join(
                db.Networks.AsNoTracking().Where(n => n.IsActive && n.DepositEnabled),
                an => an.NetworkCode,
                n => n.Code,
                (an, n) => new { an.DepositEnabled, n.ConfirmationsRequired }
            )
            .SingleOrDefaultAsync(cancellationToken);
        if (enabled is null)
        {
            var networkExists = await db
                .Networks.AsNoTracking()
                .AnyAsync(n => n.Code == networkCode, cancellationToken);
            return networkExists ? WalletErrors.AssetNotOnNetwork : WalletErrors.NetworkNotFound;
        }

        if (!enabled.DepositEnabled)
        {
            return WalletErrors.DepositsDisabled;
        }

        var amount = decimal.Parse(command.Amount, System.Globalization.CultureInfo.InvariantCulture);
        var deposit = Deposit.Create(
            Guid.CreateVersion7(),
            command.UserId,
            networkCode,
            assetCode,
            amount,
            GenerateTxHash(),
            outputIndex: 0,
            enabled.ConfirmationsRequired,
            timeProvider.GetUtcNow()
        );

        db.Deposits.Add(deposit);
        await db.SaveChangesAsync(cancellationToken);

        return ToDto(deposit);
    }

    internal static string GenerateTxHash() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();

    private static DepositDto ToDto(Deposit deposit) =>
        new(
            deposit.Id,
            deposit.NetworkCode,
            deposit.AssetCode,
            deposit.Amount,
            deposit.TxHash,
            deposit.Confirmations,
            deposit.RequiredConfirmations,
            deposit.Status.ToString(),
            deposit.DetectedAt,
            deposit.CreditedAt
        );
}
