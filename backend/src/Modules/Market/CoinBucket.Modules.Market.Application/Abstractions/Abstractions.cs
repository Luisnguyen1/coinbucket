using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Domain.Alerts;
using CoinBucket.Modules.Market.Domain.Coins;
using CoinBucket.Modules.Market.Domain.Watchlists;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Abstractions;

/// <summary>
/// The Market module's unit of work. Handlers query it with LINQ directly (no repository layer for reads);
/// provider-specific SQL (TimescaleDB) lives behind dedicated interfaces such as <see cref="ICandleReader"/>.
/// </summary>
public interface IMarketDbContext
{
    DbSet<Coin> Coins { get; }

    DbSet<PriceTick> PriceTicks { get; }

    DbSet<WatchlistItem> WatchlistItems { get; }

    DbSet<CoinCategory> CoinCategories { get; }

    DbSet<CoinCategoryLink> CoinCategoryLinks { get; }

    DbSet<CoinViewCount> CoinViewCounts { get; }

    DbSet<FxRate> FxRates { get; }

    DbSet<PriceAlert> PriceAlerts { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface ICandleReader
{
    /// <summary>Most recent <paramref name="limit"/> candles of a coin, ascending by time.</summary>
    Task<IReadOnlyList<Candle>> GetCandlesAsync(
        Guid coinId,
        CandleInterval interval,
        int limit,
        CancellationToken cancellationToken
    );
}

/// <summary>Serves compact 7-day sparkline series for many coins in a single query.</summary>
public interface ISparklineReader
{
    /// <summary>
    /// Last observed price per <paramref name="points"/> equal-width buckets over the last
    /// <paramref name="days"/> days, ascending by time, for every requested coin.
    /// </summary>
    Task<IReadOnlyList<SparklinePoint>> GetSparklinesAsync(
        IReadOnlyList<Guid> coinIds,
        int days,
        int points,
        CancellationToken cancellationToken
    );
}

/// <summary>One sparkline sample. <see cref="Time"/> is the bucket start in Unix seconds.</summary>
public sealed record SparklinePoint(Guid CoinId, long Time, decimal PriceUsd);

/// <summary>A coin quote as reported by an external market data provider.</summary>
public sealed record ProviderCoinQuote(string ExternalId, string Symbol, string Name, CoinMarketData Data);

/// <summary>A coin category (e.g. "layer-1") as reported by an external market data provider.</summary>
public sealed record ProviderCategory(string ExternalId, string Name);

public sealed record PricePoint(DateTimeOffset Time, decimal PriceUsd);

/// <summary>Source of market data (CoinGecko, simulated, later our own exchange trades).</summary>
public interface IMarketDataProvider
{
    /// <summary>Minimum pause between history requests, to respect the provider's rate limits.</summary>
    TimeSpan HistoryRequestDelay { get; }

    Task<IReadOnlyList<ProviderCoinQuote>> GetTopCoinsAsync(int count, CancellationToken cancellationToken);

    Task<IReadOnlyList<PricePoint>> GetPriceHistoryAsync(
        string externalId,
        int days,
        CancellationToken cancellationToken
    );

    /// <summary>All categories known to the provider (e.g. CoinGecko /coins/categories/list).</summary>
    Task<IReadOnlyList<ProviderCategory>> GetCategoriesAsync(CancellationToken cancellationToken);

    /// <summary>Category external ids assigned to one coin (e.g. CoinGecko /coins/{id} "categories").</summary>
    Task<IReadOnlyList<string>> GetCoinCategoryIdsAsync(string externalId, CancellationToken cancellationToken);
}

/// <summary>Static facts about the market data feed, exposed to clients so they can detect stale data.</summary>
public interface IMarketFeedInfo
{
    /// <summary>Configured pause between market data syncs (<c>MarketData:SyncIntervalSeconds</c>).</summary>
    int SyncIntervalSeconds { get; }

    /// <summary>Active provider, e.g. "CoinGecko" or "Simulated".</summary>
    string ProviderName { get; }
}

/// <summary>Source of fiat FX rates; all rates are "units per 1 USD".</summary>
public interface IFxRateProvider
{
    Task<IReadOnlyDictionary<string, decimal>> GetRatesPerUsdAsync(CancellationToken cancellationToken);
}

/// <summary>Read side of FX rates (cached), used to convert USD amounts into a display currency.</summary>
public interface IFxService
{
    /// <summary>All supported currencies with their current rates and the last sync time.</summary>
    Task<Result<FxSnapshot>> GetSnapshotAsync(CancellationToken cancellationToken);

    /// <summary>Rate for one currency, or <see cref="MarketErrors.CurrencyNotSupported"/> if unknown.</summary>
    Task<Result<decimal>> GetRateAsync(string currency, CancellationToken cancellationToken);
}

/// <summary>Cached snapshot of the rates table (all amounts are per 1 USD; USD itself is 1).</summary>
public sealed record FxSnapshot(
    string BaseCurrency,
    IReadOnlyDictionary<string, decimal> Rates,
    DateTimeOffset UpdatedAt
);

/// <summary>Price update pushed to connected clients (SignalR methods <c>TickerUpdated</c> batch and <c>CoinTickUpdated</c>).</summary>
public sealed record TickerDto(
    string Slug,
    string Symbol,
    decimal PriceUsd,
    decimal? Change24hPct,
    decimal? Volume24hUsd,
    decimal? MarketCapUsd,
    DateTimeOffset Timestamp
);

public interface ITickerPublisher
{
    /// <summary>
    /// Broadcasts the global ticker batch (market table) and, additionally, per-coin pushes to the
    /// hub groups of each coin subscribed via <c>SubscribeCoin</c>.
    /// </summary>
    Task PublishAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken);
}

public static class MarketCacheTags
{
    /// <summary>Invalidated after every market data sync.</summary>
    public const string Market = "market";

    /// <summary>Invalidated after every FX rate sync.</summary>
    public const string Fx = "market-fx";
}