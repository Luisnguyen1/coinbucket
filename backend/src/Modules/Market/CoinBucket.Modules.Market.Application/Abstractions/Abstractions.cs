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

/// <summary>A coin quote as reported by an external market data provider.</summary>
public sealed record ProviderCoinQuote(string ExternalId, string Symbol, string Name, CoinMarketData Data);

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
}

/// <summary>Price update pushed to connected clients (SignalR method <c>TickerUpdated</c>).</summary>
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
    Task PublishAsync(IReadOnlyList<TickerDto> tickers, CancellationToken cancellationToken);
}

public static class MarketCacheTags
{
    /// <summary>Invalidated after every market data sync.</summary>
    public const string Market = "market";
}
