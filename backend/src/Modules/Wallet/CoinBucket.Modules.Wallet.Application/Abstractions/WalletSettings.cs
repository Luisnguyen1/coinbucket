namespace CoinBucket.Modules.Wallet.Application.Abstractions;

/// <summary>
/// USD valuation for risk banding and the KYC limits check (CUS-005/006). The simulated
/// implementation reads configured reference prices; the Market module's price feed is the production
/// source once cross-module pricing is wired (see module report).
/// </summary>
public interface IUsdPriceSource
{
    /// <summary>Latest USD price for an asset code, or null when unknown.</summary>
    decimal? GetUsdPrice(string assetCode);
}

/// <summary>Simulated USD prices used until the Market price feed is wired in (defaults in WalletOptions).</summary>
public sealed class ConfiguredUsdPriceSource(IReadOnlyDictionary<string, decimal> prices) : IUsdPriceSource
{
    public decimal? GetUsdPrice(string assetCode) =>
        prices.TryGetValue(assetCode.Trim().ToUpperInvariant(), out var price) ? price : null;
}

/// <summary>
/// Withdrawal risk banding (CUS-006): withdrawals with a USD-equivalent value strictly below
/// <see cref="AutoApproveBelowUsd"/> are auto-approved; at or above it two distinct admins must
/// approve. Bound from <c>Wallet:Withdrawal:AutoApproveBelowUsd</c> (default 500).
/// </summary>
public sealed record WithdrawalRiskSettings(decimal AutoApproveBelowUsd);

/// <summary>Parsed settings for the simulated deposit generator (CUS-004 demo).</summary>
public sealed record DepositSimulationSettings(int MaxDepositsPerPoll, decimal MinAmount, decimal MaxAmount);
