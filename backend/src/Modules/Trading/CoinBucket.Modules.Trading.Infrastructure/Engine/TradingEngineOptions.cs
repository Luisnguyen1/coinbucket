using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Tuning knobs for the engine host. Snapshot cadence bounds recovery time (replay at most
/// <see cref="SnapshotCommandInterval"/> commands); batch size trades ack latency for log throughput.
/// </summary>
public sealed class TradingEngineOptions
{
    public const string SectionName = "TradingEngine";

    /// <summary>Seed pairs registered at startup. Production registration comes from TRD-001 pair config.</summary>
    public string[] Pairs { get; set; } = ["BTCUSDT"];

    /// <summary>Filters applied to every seed pair unless overridden via <see cref="TradingEngineHost.RegisterPair"/>.</summary>
    public decimal DefaultTickSize { get; set; } = 0.01m;

    public decimal DefaultStepSize { get; set; } = 0.000001m;

    public decimal DefaultMinNotional { get; set; } = 10m;

    /// <summary>Maximum commands drained from a pair's channel per group commit (latency/throughput knob).</summary>
    public int CommandBatchSize { get; set; } = 64;

    /// <summary>Snapshot at least every N applied commands (TRD-004 default 100k).</summary>
    public int SnapshotCommandInterval { get; set; } = 100_000;

    /// <summary>Snapshot at least every T seconds of command activity (TRD-004 default 60).</summary>
    public int SnapshotMaxAgeSeconds { get; set; } = 60;

    /// <summary>How long StopAsync waits for loops to drain and final snapshots to land.</summary>
    public int ShutdownTimeoutSeconds { get; set; } = 30;

    // --- TRD-002/009: placement estimation and risk knobs ---

    /// <summary>Buffer added on top of a market buy's walked-book cost when locking quote funds (percent).</summary>
    [Range(0, 50)]
    public decimal MarketOrderSlippageBufferPercent { get; set; } = 2m;

    /// <summary>Auto-halt a pair when the last trade price moves more than this percent within 60s (TRD-009).</summary>
    [Range(1, 100)]
    public decimal CircuitBreakerPercent { get; set; } = 20m;

    // --- MDX: market data fan-out ---

    /// <summary>Depth/ticker hub push cadence per pair (ms); trades push immediately.</summary>
    [Range(50, 5000)]
    public int MarketDataPushIntervalMs { get; set; } = 250;

    /// <summary>Depth levels maintained per pair (top slices served from the cache).</summary>
    [Range(5, 100)]
    public int DepthCacheLevels { get; set; } = 100;

    /// <summary>Depth levels pushed per DepthUpdated hub message.</summary>
    [Range(5, 100)]
    public int DepthPushLevels { get; set; } = 20;

    // --- Demo market maker (MDX demo data) ---

    /// <summary>
    /// Enables the demo market maker worker. Null (default) resolves to enabled only in Development;
    /// set explicitly for other environments. Leader-gated on Redis in multi-instance deployments.
    /// </summary>
    public bool? DemoMarketMaker { get; set; }

    /// <summary>Reference prices used before the first trade, as "BTCUSDT=65000" entries (optional).</summary>
    public string[] DemoSeedPrices { get; set; } = [];

    /// <summary>Base/quote funds credited to the demo bot account at startup (quote units, base units).</summary>
    public decimal DemoBotQuoteFunds { get; set; } = 1_000_000m;

    public decimal DemoBotBaseFunds { get; set; } = 100m;

    // --- TRD-008: fee tier recomputation ---

    /// <summary>Seconds between 30-day volume tier recomputations (daily = 86400; 0 disables).</summary>
    public int FeeTierRecalcIntervalSeconds { get; set; } = 86_400;

    /// <summary>Seconds between settlement sweeps of trades left unsettled by a failure.</summary>
    public int SettlementRetryIntervalSeconds { get; set; } = 30;

    // --- GRW-003: portfolio snapshots ---

    public PortfolioOptions Portfolio { get; set; } = new();
}

/// <summary>Portfolio snapshot worker tuning (GRW-003). Convert knobs live in the Application layer.</summary>
public sealed class PortfolioOptions
{
    /// <summary>Seconds between snapshot passes (hourly = 3600; 0 disables the worker).</summary>
    [Range(0, 86_400)]
    public int SnapshotIntervalSeconds { get; set; } = 3_600;

    /// <summary>Users with order activity inside this window get snapshots.</summary>
    [Range(1, 365)]
    public int ActivityWindowDays { get; set; } = 30;
}
