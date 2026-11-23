using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Coins;

/// <summary>
/// Records one coin-page view. Design choice: instead of a raw per-view event stream, views are stored as
/// hourly bucketed counters (market.coin_view_counts) — one upserted row per coin per hour, which is all the
/// "most viewed in the last 24h" trending calculation needs and keeps the table tiny.
/// </summary>
public sealed record RecordCoinViewCommand(string Slug) : ICommand;

internal sealed class RecordCoinViewHandler(IMarketDbContext db, TimeProvider timeProvider)
    : ICommandHandler<RecordCoinViewCommand>
{
    public async Task<Result> Handle(RecordCoinViewCommand command, CancellationToken cancellationToken)
    {
        var slug = command.Slug.Trim().ToLowerInvariant();
        var coinId = await db
            .Coins.AsNoTracking()
            .Where(c => c.Slug == slug)
            .Select(c => (Guid?)c.Id)
            .SingleOrDefaultAsync(cancellationToken);

        if (coinId is null)
        {
            return MarketErrors.CoinNotFound(slug);
        }

        await RecordAsync(coinId.Value, cancellationToken);
        return Result.Success();
    }

    private async Task RecordAsync(Guid coinId, CancellationToken cancellationToken)
    {
        var hour = CoinViewCount.HourBucket(timeProvider.GetUtcNow());

        // Fast path: the hour bucket already exists — a single indexed UPDATE.
        var updated = await db
            .CoinViewCounts.Where(v => v.CoinId == coinId && v.Hour == hour)
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.ViewCount, v => v.ViewCount + 1), cancellationToken);

        if (updated > 0)
        {
            return;
        }

        // First view of this hour: insert. Two concurrent firsts race on the PK; the loser retries as an update.
        db.CoinViewCounts.Add(new CoinViewCount(coinId, hour));
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            await db
                .CoinViewCounts.Where(v => v.CoinId == coinId && v.Hour == hour)
                .ExecuteUpdateAsync(s => s.SetProperty(v => v.ViewCount, v => v.ViewCount + 1), cancellationToken);
        }
    }
}
