using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CoinBucket.Modules.Trading.Infrastructure.Persistence;

/// <summary>
/// EF Core implementation of the write-ahead command log on the module's own schema. Batches are appended
/// in one SaveChanges (Npgsql folds multi-row inserts into a single round trip — group commit); the
/// (pair, sequence) primary key makes double-append impossible. Database-level failures (connection
/// blips, deadlocks, lock timeouts) are retried with a fresh context — a failed transaction appends
/// nothing, so re-inserting the same rows is safe. Halting the pair stays reserved for errors that
/// persist across retries.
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
        var lastSequence = commands[^1].Sequence;
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                await AppendOnceAsync(pair, commands, cancellationToken);
                return;
            }
            catch (DbUpdateException ex) when (IsDuplicateKey(ex) && attempt > 0)
            {
                if (await IsDurableAsync(pair, lastSequence, cancellationToken))
                {
                    // The commit landed but its acknowledgment was lost (e.g. connection reset after
                    // COMMIT); the re-insert hit the PK. The log already contains this batch — success.
                    return;
                }
            }
            catch (Exception ex) when (attempt < 6 && ex is not OperationCanceledException)
            {
                // Any failure leaves the transaction rolled back — nothing was appended — so retrying the
                // same batch is always safe. Exponential backoff capped at 1s: a starved database
                // (container host under load) can take seconds to accept writes again; surviving that
                // beats halting the pair.
                await Task.Delay(TimeSpan.FromMilliseconds(Math.Min(125 * (1 << attempt), 1000)), cancellationToken);
            }
        }
    }

    private static bool IsDuplicateKey(DbUpdateException exception) =>
        exception.InnerException is NpgsqlException pg && pg.SqlState == "23505";

    private async Task<bool> IsDurableAsync(string pair, long throughSequence, CancellationToken cancellationToken) =>
        await GetMaxSequenceAsync(pair, cancellationToken) >= throughSequence;

    private async Task AppendOnceAsync(
        string pair,
        IReadOnlyList<LoggedCommand> commands,
        CancellationToken cancellationToken
    )
    {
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
