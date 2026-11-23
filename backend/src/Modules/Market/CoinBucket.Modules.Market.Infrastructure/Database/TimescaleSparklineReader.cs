using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Infrastructure.Database;

/// <summary>
/// Serves sparklines for many coins in a single query: last observed price per equal-width bucket over the
/// window, grouped by coin (time_bucket over the raw hypertable; sparkline windows stay inside the 7-day
/// compression boundary so no chunk is ever decompressed).
/// </summary>
internal sealed class TimescaleSparklineReader(MarketDbContext db, TimeProvider timeProvider) : ISparklineReader
{
    public async Task<IReadOnlyList<SparklinePoint>> GetSparklinesAsync(
        IReadOnlyList<Guid> coinIds,
        int days,
        int points,
        CancellationToken cancellationToken
    )
    {
        var from = timeProvider.GetUtcNow().AddDays(-days);
        var bucketSeconds = Math.Max((long)Math.Round(days * 24 * 3600 / (double)points), 60);

        var rows = await db
            .Database.SqlQuery<SparklineRow>(
                $"""
                SELECT t.coin_id                                                        AS coin_id,
                       extract(epoch FROM time_bucket(make_interval(secs => {bucketSeconds}), t.time))::bigint AS time,
                       last(t.price_usd, t.time)                                         AS price
                FROM market.price_ticks t
                WHERE t.coin_id = ANY({coinIds.ToArray()}) AND t.time >= {from}
                GROUP BY t.coin_id, 2
                ORDER BY t.coin_id, 2
                """
            )
            .ToListAsync(cancellationToken);

        return rows.Select(r => new SparklinePoint(r.CoinId, r.Time, r.Price)).ToList();
    }

    private sealed record SparklineRow(Guid CoinId, long Time, decimal Price);
}
