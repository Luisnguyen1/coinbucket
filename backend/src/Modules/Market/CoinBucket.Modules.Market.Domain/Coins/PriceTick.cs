namespace CoinBucket.Modules.Market.Domain.Coins;

/// <summary>
/// One observed price of a coin at a point in time. Stored in a TimescaleDB hypertable and aggregated into
/// OHLC candles with <c>time_bucket</c>. Append-only; never updated.
/// </summary>
public sealed class PriceTick
{
    // Required by EF Core.
    private PriceTick() { }

    public PriceTick(Guid coinId, DateTimeOffset time, decimal priceUsd, decimal? volume24hUsd)
    {
        CoinId = coinId;
        Time = time;
        PriceUsd = priceUsd;
        Volume24hUsd = volume24hUsd;
    }

    public Guid CoinId { get; private set; }

    public DateTimeOffset Time { get; private set; }

    public decimal PriceUsd { get; private set; }

    public decimal? Volume24hUsd { get; private set; }
}
