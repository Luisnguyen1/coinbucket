using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Infrastructure.Persistence;

/// <summary>
/// Snapshots on the module's own schema. Writes only ever insert (a snapshot at the same sequence is
/// replaced by the unique index conflict); reads take the newest row per pair.
/// </summary>
public sealed class SnapshotStore(IDbContextFactory<TradingDbContext> dbFactory, TimeProvider timeProvider)
    : IEngineSnapshotStore
{
    public async Task SaveAsync(string pair, long lastSequence, string stateJson, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.EngineSnapshots.Add(
            new EngineSnapshotRow
            {
                Pair = pair,
                LastSequence = lastSequence,
                StateJson = stateJson,
                CreatedAt = timeProvider.GetUtcNow(),
            }
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<EngineSnapshotRecord?> LoadLatestAsync(string pair, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var row = await db
            .EngineSnapshots.AsNoTracking()
            .Where(r => r.Pair == pair)
            .OrderByDescending(r => r.LastSequence)
            .FirstOrDefaultAsync(cancellationToken);
        return row is null ? null : new EngineSnapshotRecord(row.Pair, row.LastSequence, row.StateJson, row.CreatedAt);
    }
}
