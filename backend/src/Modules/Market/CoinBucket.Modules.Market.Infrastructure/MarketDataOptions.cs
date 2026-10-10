using System.ComponentModel.DataAnnotations;

namespace CoinBucket.Modules.Market.Infrastructure;

public enum MarketDataProviderKind
{
    /// <summary>Live data from the CoinGecko public API (rate limited; set an API key for higher limits).</summary>
    CoinGecko,

    /// <summary>Offline random-walk prices for ~20 well-known coins. Used by tests and when offline.</summary>
    Simulated,
}

public sealed class MarketDataOptions
{
    public const string SectionName = "MarketData";

    public MarketDataProviderKind Provider { get; init; } = MarketDataProviderKind.CoinGecko;

    /// <summary>Run the background sync worker. Disable on secondary instances until leader election exists.</summary>
    public bool EnableSync { get; init; } = true;

    [Range(5, 3600)]
    public int SyncIntervalSeconds { get; init; } = 60;

    [Range(1, 250)]
    public int TopCoins { get; init; } = 100;

    /// <summary>How many top coins get 7 days of price history on first start (0 disables backfill).</summary>
    [Range(0, 100)]
    public int BackfillTopCoins { get; init; } = 20;

    [Range(1, 90)]
    public int BackfillDays { get; init; } = 7;

    public CoinGeckoOptions CoinGecko { get; init; } = new();
}

public sealed class CoinGeckoOptions
{
    [Required, Url]
    public string BaseUrl { get; init; } = "https://api.coingecko.com/api/v3/";

    /// <summary>Optional CoinGecko demo API key (header x-cg-demo-api-key). Store in user-secrets, never in git.</summary>
    public string? ApiKey { get; init; }
}
