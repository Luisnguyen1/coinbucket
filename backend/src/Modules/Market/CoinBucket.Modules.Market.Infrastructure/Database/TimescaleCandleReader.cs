using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Infrastructure.Database;

/// <summary>Builds OHLC candles on the fly from raw price ticks using TimescaleDB's <c>time_bucket</c>.</summary>
internal sealed class TimescaleCandleReader(MarketDbContext db, TimeProvider timeProvider) : ICandleReader
{
    public async Task<IReadOnlyList<Candle>> GetCandlesAsync(
        Guid coinId,
        CandleInterval interval,
        int limit,
        CancellationToken cancellationToken
    )
    {
        var bucket = interval.Duration;
        var from = timeProvider.GetUtcNow() - bucket * limit;

        var rows = await db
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

        return rows.Select(r => new Candle(r.Time, r.Open, r.High, r.Low, r.Close)).ToList();
    }

    private sealed record CandleRow(long Time, decimal Open, decimal High, decimal Low, decimal Close);
}
