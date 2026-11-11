namespace CoinBucket.Modules.Market.Domain.Coins;

/// <summary>
/// Lightweight page-view counter, bucketed per hour: one row per (coin, hour).
/// A full per-view event stream would be far heavier than the "which coins are trending" question
/// needs, so views collapse into hourly counters that are summed over the last 24h for trending.
/// </summary>
public sealed class CoinViewCount
{
    // Required by EF Core.
    private CoinViewCount() { }

    public CoinViewCount(Guid coinId, DateTimeOffset hour)
    {
        CoinId = coinId;
        Hour = hour;
        ViewCount = 1;
    }

    public Guid CoinId { get; private set; }

    /// <summary>Start of the hour this counter covers (UTC).</summary>
    public DateTimeOffset Hour { get; private set; }

    public int ViewCount { get; private set; }

    public void Increment() => ViewCount++;

    /// <summary>Truncates a timestamp to the start of its hour (the bucket key).</summary>
    public static DateTimeOffset HourBucket(DateTimeOffset time) =>
        new(time.Year, time.Month, time.Day, time.Hour, 0, 0, time.Offset);
}
