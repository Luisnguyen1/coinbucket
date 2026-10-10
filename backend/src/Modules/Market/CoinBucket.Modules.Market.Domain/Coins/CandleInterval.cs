namespace CoinBucket.Modules.Market.Domain.Coins;

/// <summary>Supported chart resolutions. The code (e.g. "1h") is what clients send.</summary>
public sealed record CandleInterval(string Code, TimeSpan Duration)
{
    public static readonly CandleInterval FifteenMinutes = new("15m", TimeSpan.FromMinutes(15));
    public static readonly CandleInterval OneHour = new("1h", TimeSpan.FromHours(1));
    public static readonly CandleInterval FourHours = new("4h", TimeSpan.FromHours(4));
    public static readonly CandleInterval OneDay = new("1d", TimeSpan.FromDays(1));

    public static IReadOnlyList<CandleInterval> All { get; } = [FifteenMinutes, OneHour, FourHours, OneDay];

    public static bool TryParse(string? code, out CandleInterval interval)
    {
        interval = All.FirstOrDefault(i => string.Equals(i.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase))!;
        return interval is not null;
    }
}

/// <summary>Open/high/low/close for one interval. <see cref="Time"/> is the bucket start in Unix seconds.</summary>
public sealed record Candle(long Time, decimal Open, decimal High, decimal Low, decimal Close);
