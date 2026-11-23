using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Wallet.Infrastructure;

public sealed class WalletOptions
{
    public const string SectionName = "Wallet";

    public WithdrawalOptions Withdrawal { get; init; } = new();

    public PricingOptions Pricing { get; init; } = new();

    public DepositSimulationOptions DepositSimulation { get; init; } = new();

    public WithdrawalProcessingOptions WithdrawalProcessing { get; init; } = new();

    public ReconciliationOptions Reconciliation { get; init; } = new();

    public CustodySimulatorOptions CustodySimulator { get; init; } = new();
}

/// <summary>Withdrawal risk banding (CUS-006).</summary>
public sealed class WithdrawalOptions
{
    /// <summary>
    /// Withdrawals with a USD-equivalent value strictly below this are auto-approved; at or above it
    /// two distinct admins must approve.
    /// </summary>
    [Range(0, 10_000_000)]
    public decimal AutoApproveBelowUsd { get; init; } = 500m;
}

/// <summary>Simulated USD reference prices until the Market price feed is wired in (CUS-005).</summary>
public sealed class PricingOptions
{
    public IReadOnlyDictionary<string, decimal> UsdPrices { get; init; } =
        new Dictionary<string, decimal>
        {
            ["BTC"] = 65_000m,
            ["ETH"] = 3_500m,
            ["USDT"] = 1m,
            ["USDC"] = 1m,
        };
}

/// <summary>Simulated deposit generator settings (CUS-004 demo; worker also needs Development).</summary>
public sealed class DepositSimulationOptions
{
    /// <summary>
    /// Tri-state gate: null (unset) = on only in the Development environment; true/false force it on/off.
    /// </summary>
    public bool? Enabled { get; init; }

    [Range(1, 600)]
    public int IntervalSeconds { get; init; } = 20;

    /// <summary>Random incoming transactions invented per poll.</summary>
    [Range(0, 50)]
    public int MaxDepositsPerPoll { get; init; } = 3;

    public decimal MinAmount { get; init; } = 0.01m;

    public decimal MaxAmount { get; init; } = 2.0m;

    public LeadershipOptions Leadership { get; init; } = new() { LockKey = "coinbucket:wallet:deposit-leader" };
}

/// <summary>Withdrawal broadcast/tracking worker (CUS-007).</summary>
public sealed class WithdrawalProcessingOptions
{
    /// <summary>0 disables the worker.</summary>
    [Range(0, 600)]
    public int IntervalSeconds { get; init; } = 5;

    public LeadershipOptions Leadership { get; init; } = new() { LockKey = "coinbucket:wallet:withdrawal-leader" };
}

/// <summary>Reconciliation job settings (RCN-001).</summary>
public sealed class ReconciliationOptions
{
    /// <summary>0 disables the worker.</summary>
    [Range(0, 86_400)]
    public int IntervalSeconds { get; init; } = 3600;

    public LeadershipOptions Leadership { get; init; } = new() { LockKey = "coinbucket:wallet:reconciliation-leader" };
}

/// <summary>Simulated custody provider tuning (ADR-0007 simulated implementation).</summary>
public sealed class CustodySimulatorOptions
{
    /// <summary>HMAC key for deterministic address derivation. Dev-only secret; never a real key.</summary>
    [MinLength(8)]
    public string Seed { get; init; } = "coinbucket-simulated-custody";

    /// <summary>How long a simulated broadcast stays Pending before reporting Confirmed (tests set 0).</summary>
    [Range(0, 600)]
    public int ConfirmationSeconds { get; init; } = 30;
}

/// <summary>Redis leader gate so only one replica runs a Wallet worker loop.</summary>
public sealed class LeadershipOptions
{
    public string LockKey { get; init; } = "coinbucket:wallet:leader";

    /// <summary>Lease covering one tick; ticks are short, no renewal needed.</summary>
    [Range(10, 600)]
    public int LeaseSeconds { get; init; } = 60;
}
