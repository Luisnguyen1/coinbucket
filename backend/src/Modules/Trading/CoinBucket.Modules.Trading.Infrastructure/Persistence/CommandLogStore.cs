using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation of the write-ahead command log on the module's own schema. Batches are appended
/// in one SaveChanges (Npgsql folds multi-row inserts into a single round trip — group commit); the
/// (pair, sequence) primary key makes double-append impossible.
/// </summary>
public sealed class CommandLogStore(IDbContextFactory<TradingDbContext> dbFactory, TimeProvider timeProvider)
    : ICommandLogStore
{
    public async Task AppendBatchAsync(
        string pair,
        IReadOnlyList<LoggedCommand> commands,
        CancellationToken cancellationToken
    )
    {
        ArgumentNullException.ThrowIfNull(commands);
        var appendedAt = timeProvider.GetUtcNow();
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        db.CommandLog.AddRange(
            commands.Select(c => new CommandLogEntry
            {
                Pair = pair,
                Sequence = c.Sequence,
                CommandJson = EngineJson.SerializeCommand(c.Command),
                AppendedAt = appendedAt,
            })
        );
        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<long> GetMaxSequenceAsync(string pair, CancellationToken cancellationToken)
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        return await db
                .CommandLog.AsNoTracking()
                .Where(e => e.Pair == pair)
                .Select(e => (long?)e.Sequence)
                .MaxAsync(cancellationToken)
            ?? 0;
    }

    public async IAsyncEnumerable<LoggedCommand> ReadAfterAsync(
        string pair,
        long afterSequence,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default
    )
    {
        await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
        var entries = db
            .CommandLog.AsNoTracking()
            .Where(e => e.Pair == pair && e.Sequence > afterSequence)
            .OrderBy(e => e.Sequence)
            .AsAsyncEnumerable();
        await foreach (var entry in entries.WithCancellation(cancellationToken))
        {
            yield return new LoggedCommand(entry.Sequence, EngineJson.DeserializeCommand(entry.CommandJson));
        }
    }
}
