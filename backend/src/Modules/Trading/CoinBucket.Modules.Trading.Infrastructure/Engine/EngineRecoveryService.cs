using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Persistence;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Startup recovery (TRD-004): load the pair's newest snapshot, then replay every logged command with a
/// higher sequence. Because the engine is a pure state machine, the rebuilt matcher is identical to the
/// pre-crash one — same book, same priorities, same last trade price, and the trade counter resumes so
/// future trade ids continue the pre-crash sequence. Replayed events are NOT re-emitted: downstream
/// consumers key on deterministic ids for exactly-once, and they already saw the original events.
/// </summary>
public sealed class EngineRecoveryService(
    ICommandLogStore commandLog,
    IEngineSnapshotStore snapshotStore,
    EngineHostLog log
)
{
    public async Task<MatchingEngine> RecoverAsync(PairConfig config, CancellationToken cancellationToken)
    {
        var record = await snapshotStore.LoadLatestAsync(config.Symbol, cancellationToken).ConfigureAwait(false);
        long snapshotSequence;
        MatchingEngine engine;
        if (record is null)
        {
            snapshotSequence = 0;
            engine = new MatchingEngine(config);
        }
        else
        {
            snapshotSequence = record.LastSequence;
            engine = MatchingEngine.Restore(config, EngineJson.DeserializeSnapshot(record.StateJson));
        }

        var replayed = 0;
        await foreach (
            var logged in commandLog
                .ReadAfterAsync(config.Symbol, snapshotSequence, cancellationToken)
                .ConfigureAwait(false)
        )
        {
            engine.Apply(logged.Command);
            replayed++;
        }

        log.PairRecovered(config.Symbol, snapshotSequence, replayed, engine.Sequence);
        return engine;
    }
}
