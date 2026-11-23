namespace CoinBucket.Modules.Trading.Domain.Fees;

/// <summary>
/// One VIP tier of the maker/taker fee schedule (TRD-008). A user's tier is the highest tier whose
/// <see cref="VolumeThresholdUsd"/> their rolling 30-day traded volume (USD) meets; rates are basis points
/// (1 bps = 0.01%). Fees are rounded UP per ADR-0005.
/// </summary>
public sealed class FeeTier
{
    public const int MaxTier = 9;

    public const int MaxBps = 500;

    // Required by EF Core.
    private FeeTier() { }

    public int Tier { get; private set; }

    /// <summary>Rolling 30-day traded volume (USD) at which this tier applies. Tier 0 is always 0.</summary>
    public decimal VolumeThresholdUsd { get; private set; }

    public int MakerBps { get; private set; }

    public int TakerBps { get; private set; }

    public static FeeTier Create(int tier, decimal volumeThresholdUsd, int makerBps, int takerBps)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(tier);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(tier, MaxTier);
        ArgumentOutOfRangeException.ThrowIfNegative(volumeThresholdUsd);
        ArgumentOutOfRangeException.ThrowIfLessThan(makerBps, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(makerBps, MaxBps);
        ArgumentOutOfRangeException.ThrowIfLessThan(takerBps, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(takerBps, MaxBps);

        return new FeeTier
        {
            Tier = tier,
            VolumeThresholdUsd = volumeThresholdUsd,
            MakerBps = makerBps,
            TakerBps = takerBps,
        };
    }

    public void UpdateRates(int makerBps, int takerBps)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(makerBps, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(makerBps, MaxBps);
        ArgumentOutOfRangeException.ThrowIfLessThan(takerBps, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(takerBps, MaxBps);
        MakerBps = makerBps;
        TakerBps = takerBps;
    }

    /// <summary>The default fee schedule seeded by the migration (volumes in USD, rates in bps; maker ≤ taker).</summary>
    public static IReadOnlyList<FeeTier> DefaultSchedule() =>
        [
            Create(0, 0m, 10, 10),
            Create(1, 10_000m, 8, 9),
            Create(2, 50_000m, 7, 8),
            Create(3, 100_000m, 6, 7),
            Create(4, 250_000m, 5, 6),
            Create(5, 500_000m, 4, 5),
            Create(6, 1_000_000m, 3, 4),
            Create(7, 2_500_000m, 2, 3),
            Create(8, 5_000_000m, 2, 2),
            Create(9, 10_000_000m, 1, 2),
        ];
}
