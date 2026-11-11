using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>Source-generated logging for the engine host (never logs order payload details — ids and counters only).</summary>
public sealed partial class EngineHostLog(ILogger<TradingEngineHost> logger)
{
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Trading engine host started: {PairCount} pair(s), recovered in {ElapsedMs} ms"
    )]
    public partial void HostStarted(int pairCount, long elapsedMs);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Trading engine host stopped gracefully: {PairCount} pair(s), drained in {ElapsedMs} ms"
    )]
    public partial void HostStopped(int pairCount, long elapsedMs);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Trading pair {Pair} loop halted after command log append failed at sequence {Sequence}: {Reason}. Commands are rejected until restart."
    )]
    public partial void PairHalted(string pair, long sequence, string reason);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "Engine event sink threw while handling batch for {Pair} sequence {Sequence}; batch dropped from the sink but engine state is authoritative."
    )]
    public partial void EventSinkFailed(string pair, long sequence, Exception error);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Failed to persist engine snapshot for {Pair} at sequence {Sequence}; recovery will replay from the previous snapshot."
    )]
    public partial void SnapshotFailed(string pair, long sequence, Exception error);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Recovered {Pair} from snapshot sequence {SnapshotSequence} + {ReplayedCommands} logged commands to sequence {Sequence}"
    )]
    public partial void PairRecovered(string pair, long snapshotSequence, int replayedCommands, long sequence);

    [LoggerMessage(Level = LogLevel.Information, Message = "Snapshot saved for {Pair} at sequence {Sequence}")]
    public partial void SnapshotSaved(string pair, long sequence);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Trading pair {Pair} started at runtime (admin pair creation); loop joined the host"
    )]
    public partial void PairStarted(string pair);
}
