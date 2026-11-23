using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Infrastructure.Database;

/// <summary>
/// Builds OHLC candles for a coin. 1h and 1d candles are served from the TimescaleDB continuous aggregates
/// (market.candles_1h / market.candles_1d, created in the migration — MKT-006); their real-time aggregation
/// covers the most recent, not-yet-materialized buckets straight from the raw hypertable. Sub-hour and 4h
/// intervals are aggregated on the fly with time_bucket.
/// </summary>
internal sealed class TimescaleCandleReader(MarketDbContext db, TimeProvider timeProvider) : ICandleReader
{
    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(
        Guid coinId,
        CandleInterval interval,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var from = timeProvider.GetUtcNow() - interval.Duration * limit;

        List<CandleRow> rows;
        if (interval == CandleInterval.OneHour)
        {
            // The view is unioned with raw ticks by Timescale's real-time aggregation for buckets newer
            // than the materialization watermark, so freshly inserted ticks are visible immediately.
            rows = await db
                .Database.SqlQuery<CandleRow>(
                    $"""
                    SELECT extract(epoch FROM bucket)::bigint AS time,
                           open_price  AS open,
                           high_price  AS high,
                           low_price   AS low,
                           close_price AS close
                    FROM market.candles_1h c
                    WHERE c.coin_id = {coinId} AND c.bucket >= {from}
                    ORDER BY bucket DESC
                    LIMIT {limit}
                    """
                )
                .ToListAsync(cancellationToken);
        }
        else if (interval == CandleInterval.OneDay)
        {
            rows = await db
                .Database.SqlQuery<CandleRow>(
                    $"""
                    SELECT extract(epoch FROM bucket)::bigint AS time,
                           open_price  AS open,
                           high_price  AS high,
                           low_price   AS low,
                           close_price AS close
                    FROM market.candles_1d c
                    WHERE c.coin_id = {coinId} AND c.bucket >= {from}
                    ORDER BY bucket DESC
                    LIMIT {limit}
                    """
                )
                .ToListAsync(cancellationToken);
        }
        else
        {
            var bucket = interval.Duration;
            rows = await db
                .Database.SqlQuery<CandleRow>(
                    $"""
                    SELECT extract(epoch FROM time_bucket({bucket}, t.time))::bigint AS time,
                           first(t.price_usd, t.time) AS open,
                           max(t.price_usd)           AS high,
                           min(t.price_usd)           AS low,
                           last(t.price_usd, t.time)  AS close
                    FROM market.price_ticks t
                    WHERE t.coin_id = {coinId} AND t.time >= {from}
                    GROUP BY 1
                    ORDER BY 1
                    """
                )
                .ToListAsync(cancellationToken);
        }

        if (interval == CandleInterval.OneHour || interval == CandleInterval.OneDay)
        {
            rows.Reverse(); // queried DESC to apply LIMIT, served ascending
        }

        return rows.Select(r => new Candle(r.Time, r.Open, r.High, r.Low, r.Close)).ToList();
    }

    private sealed record CandleRow(long Time, decimal Open, decimal High, decimal Low, decimal Close);
}
