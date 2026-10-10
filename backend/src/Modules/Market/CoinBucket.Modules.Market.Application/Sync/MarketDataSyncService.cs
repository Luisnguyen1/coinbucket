using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Application.Sync;

/// <summary>
/// Pulls the latest quotes from the market data provider, upserts coins, appends price ticks,
/// invalidates cached market reads and pushes tickers to connected clients.
/// </summary>
public sealed partial class MarketDataSyncService(
    IMarketDbContext db,
    IMarketDataProvider provider,
    ITickerPublisher tickerPublisher,
    HybridCache cache,
    TimeProvider timeProvider,
    ILogger<MarketDataSyncService> logger
)
{
    public async Task<int> SyncAsync(int topCoins, CancellationToken cancellationToken)
    {
        var quotes = await provider.GetTopCoinsAsync(topCoins, cancellationToken);
        if (quotes.Count == 0)
        {
            return 0;
        }

        var now = timeProvider.GetUtcNow();
        var externalIds = quotes.Select(q => q.ExternalId).ToList();
        var existing = await db
            .Coins.Where(c => externalIds.Contains(c.ExternalId))
            .ToDictionaryAsync(c => c.ExternalId, cancellationToken);

        var tickers = new List<TickerDto>(quotes.Count);
        foreach (var quote in quotes)
        {
            if (existing.TryGetValue(quote.ExternalId, out var coin))
            {
                coin.Update(quote.Symbol, quote.Name, quote.Data, now);
            }
            else
            {
                coin = Coin.Create(quote.ExternalId, quote.Symbol, quote.Name, quote.Data, now);
                db.Coins.Add(coin);
            }

            db.PriceTicks.Add(new PriceTick(coin.Id, now, coin.PriceUsd, coin.Volume24hUsd));
            tickers.Add(
                new TickerDto(
                    coin.Slug,
                    coin.Symbol,
                    coin.PriceUsd,
                    coin.Change24hPct,
                    coin.Volume24hUsd,
                    coin.MarketCapUsd,
                    now
                )
            );
        }

        await db.SaveChangesAsync(cancellationToken);
        await cache.RemoveByTagAsync(MarketCacheTags.Market, cancellationToken);
        await tickerPublisher.PublishAsync(tickers, cancellationToken);

        LogSynced(logger, quotes.Count);
        return quotes.Count;
    }

    /// <summary>
    /// Fills price history for top coins that have less than a day of ticks, so charts are useful right away.
    /// Only inserts points older than the coin's earliest existing tick.
    /// </summary>
    public async Task BackfillHistoryAsync(int maxCoins, int days, CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-1);
        var candidates = await db
            .Coins.AsNoTracking()
            .OrderBy(c => c.Rank == null)
            .ThenBy(c => c.Rank)
            .Take(maxCoins)
            .Where(c => !db.PriceTicks.Any(t => t.CoinId == c.Id && t.Time < cutoff))
            .Select(c => new { c.Id, c.ExternalId })
            .ToListAsync(cancellationToken);

        foreach (var coin in candidates)
        {
            var points = await provider.GetPriceHistoryAsync(coin.ExternalId, days, cancellationToken);
            var earliest = await db
                .PriceTicks.Where(t => t.CoinId == coin.Id)
                .MinAsync(t => (DateTimeOffset?)t.Time, cancellationToken);

            var ticks = points
                .Where(p => earliest is null || p.Time < earliest)
                .DistinctBy(p => p.Time)
                .Select(p => new PriceTick(coin.Id, p.Time, p.PriceUsd, null))
                .ToList();

            if (ticks.Count > 0)
            {
                db.PriceTicks.AddRange(ticks);
                await db.SaveChangesAsync(cancellationToken);
                LogBackfilled(logger, ticks.Count, coin.ExternalId);
            }

            await Task.Delay(provider.HistoryRequestDelay, timeProvider, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Synced {Count} coins from the market data provider")]
    private static partial void LogSynced(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Backfilled {Count} price ticks for {Coin}")]
    private static partial void LogBackfilled(ILogger logger, int count, string coin);
}
