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
}
