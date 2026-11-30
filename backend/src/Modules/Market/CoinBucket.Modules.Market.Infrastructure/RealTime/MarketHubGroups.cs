namespace CoinBucket.Modules.Market.Infrastructure.RealTime;

/// <summary>SignalR group names for the market hub (RT-002).</summary>
public static class MarketHubGroups
{
    /// <summary>Receives the full ticker batch (default for legacy clients).</summary>
    public const string AllTickers = "tickers:all";

    /// <summary>Receives a one-element ticker array for a single coin. <paramref name="slug"/> must already be normalized.</summary>
    public static string Ticker(string slug) => $"ticker:{slug}";
}
