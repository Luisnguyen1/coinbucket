using CoinBucket.Modules.Trading.Domain.Engine;

namespace CoinBucket.Modules.Trading.Application.Abstractions;

/// <summary>
/// A command durably logged before the engine applies it (write-ahead, TRD-004). Sequences are per pair,
/// strictly increasing and gap-intolerant while a host is live; the PK (pair, sequence) enforces uniqueness.
/// Appends are batched by the engine host for throughput (group commit).
/// </summary>
public interface ICommandLogStore
{
    /// <summary>Durably appends one batch in a single transaction. Sequences must be contiguous per pair.</summary>
    Task AppendBatchAsync(string pair, IReadOnlyList<LoggedCommand> commands, CancellationToken cancellationToken);

    /// <summary>Highest logged sequence for the pair (0 when the log is empty).</summary>
    Task<long> GetMaxSequenceAsync(string pair, CancellationToken cancellationToken);

    /// <summary>Streams logged commands with a sequence greater than <paramref name="afterSequence"/>, in order.</summary>
    IAsyncEnumerable<LoggedCommand> ReadAfterAsync(
        string pair,
        long afterSequence,
        CancellationToken cancellationToken = default
    );
}

/// <summary>A command with its assigned per-pair sequence; the append timestamp is stamped by the store.</summary>
public sealed record LoggedCommand(long Sequence, EngineCommand Command);

/// <summary>
/// Engine snapshots for fast recovery: created every N commands and T seconds, plus on graceful shutdown.
/// The state blob is opaque JSON of the full matcher state (book + stops + counters); loading the latest
/// snapshot and replaying newer log entries rebuilds the identical engine.
/// </summary>
public interface IEngineSnapshotStore
{
    Task SaveAsync(string pair, long lastSequence, string stateJson, CancellationToken cancellationToken);

    /// <summary>The newest snapshot for the pair, or null when none exists.</summary>
    Task<EngineSnapshotRecord?> LoadLatestAsync(string pair, CancellationToken cancellationToken);
}

public sealed record EngineSnapshotRecord(string Pair, long LastSequence, string StateJson, DateTimeOffset CreatedAt);
