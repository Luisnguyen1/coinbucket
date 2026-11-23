using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.MarketData;

public sealed record CandleDto(long OpenTime, string Open, string High, string Low, string Close, string VolumeBase);

public sealed record GetCandlesQuery(string Pair, string Interval, int Limit) : IQuery<IReadOnlyList<CandleDto>>;

/// <summary>
/// OHLCV candles built from the exchange's own trades (MDX-003). Implementation choice (documented per the
/// task): buckets are aggregated in-process from <c>trading.trade_executions</c> rather than materialized in
/// a Timescale hypertable — exchange trade volume is orders of magnitude below Market's price ticks, so the
/// window query stays trivial; swap to a Timescale continuous aggregate when volume demands it.
/// </summary>
internal sealed class GetCandlesHandler(ITradingDbContext db, TimeProvider time)
    : IQueryHandler<GetCandlesQuery, IReadOnlyList<CandleDto>>
{
    private static readonly Dictionary<string, TimeSpan> Intervals = new(StringComparer.OrdinalIgnoreCase)
    {
        ["1m"] = TimeSpan.FromMinutes(1),
        ["5m"] = TimeSpan.FromMinutes(5),
        ["15m"] = TimeSpan.FromMinutes(15),
        ["1h"] = TimeSpan.FromHours(1),
        ["4h"] = TimeSpan.FromHours(4),
        ["1d"] = TimeSpan.FromDays(1),
    };

    private const int MaxLimit = 1000;

    public async Task<Result<IReadOnlyList<CandleDto>>> Handle(
        GetCandlesQuery query,
        CancellationToken cancellationToken
    )
    {
        if (!Intervals.TryGetValue(query.Interval, out var interval))
        {
            return Error.Failure("Trading.InvalidInterval", "Interval must be one of 1m, 5m, 15m, 1h, 4h, 1d.");
        }

        var pair = query.Pair.Trim().ToUpperInvariant();
        var limit = Math.Clamp(query.Limit, 1, MaxLimit);
        var from = time.GetUtcNow() - interval * limit;

        var trades = await db
            .TradeExecutions.AsNoTracking()
            .Where(t => t.Pair == pair && t.ExecutedAt >= from)
            .OrderBy(t => t.ExecutedAt)
            .Select(t => new
            {
                t.ExecutedAt,
                t.Price,
                t.Quantity,
            })
            .ToListAsync(cancellationToken);

        var candles = new List<CandleDto>();
        var builder = default(CandleBuilder);
        foreach (var trade in trades)
        {
            var bucket = BucketStart(trade.ExecutedAt, interval);
            if (builder is null || builder.OpenTime != bucket)
            {
                if (builder is not null)
                {
                    candles.Add(builder.Build());
                }

                builder = new CandleBuilder(bucket, trade.Price, trade.Quantity);
            }
            else
            {
                builder.Add(trade.Price, trade.Quantity);
            }
        }

        if (builder is not null)
        {
            candles.Add(builder.Build());
        }

        return Result.Success((IReadOnlyList<CandleDto>)candles.TakeLast(limit).ToArray());
    }

    private static long BucketStart(DateTimeOffset timestamp, TimeSpan interval)
    {
        var ms = timestamp.ToUnixTimeMilliseconds();
        var size = (long)interval.TotalMilliseconds;
        return ms / size * size;
    }

    private sealed record CandleBuilder(long OpenTime, decimal Open)
    {
        private decimal _high = Open;
        private decimal _low = Open;
        private decimal _close = Open;
        private decimal _volume;

        public CandleBuilder(long openTime, decimal open, decimal firstQuantity)
            : this(openTime, open) => _volume = firstQuantity;

        public void Add(decimal price, decimal quantity)
        {
            _high = Math.Max(_high, price);
            _low = Math.Min(_low, price);
            _close = price;
            _volume += quantity;
        }

        public CandleDto Build() =>
            new(
                OpenTime,
                AmountText.Format(Open),
                AmountText.Format(_high),
                AmountText.Format(_low),
                AmountText.Format(_close),
                AmountText.Format(_volume)
            );
    }
}
