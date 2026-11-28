using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Alerts;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Application.Sync;

/// <summary>
/// Pulls the latest quotes from the market data provider, upserts coins, appends price ticks,
/// invalidates cached market reads, pushes tickers to connected clients and evaluates price
/// alerts (GRW-001) against the fresh prices.
/// </summary>
public sealed partial class MarketDataSyncService(
    IMarketDbContext db,
    IMarketDataProvider provider,
    ITickerPublisher tickerPublisher,
    IPriceAlertEvaluator alertEvaluator,
    HybridCache cache,
    TimeProvider timeProvider,
    MarketIngestionMetrics metrics,
    ILogger<MarketDataSyncService> logger
)
{
    public async Task<int> SyncAsync(int topCoins, CancellationToken cancellationToken)
    {
        var startedAt = timeProvider.GetTimestamp();
        IReadOnlyList<ProviderCoinQuote> quotes;
        try
        {
            quotes = await provider.GetTopCoinsAsync(topCoins, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            metrics.RecordProviderError();
            throw;
        }

        if (quotes.Count == 0)
        {
            // An empty feed is a provider anomaly: count it and leave the lag gauge growing.
            metrics.RecordProviderError();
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

        // Data is persisted and visible to readers: this is the point ingestion lag resets.
        metrics.RecordSyncSuccess(timeProvider.GetElapsedTime(startedAt), quotes.Count);

        // GRW-001: alerts are evaluated on each tick batch, right after the prices land and clients are
        // notified. Failures are contained inside the evaluator so a bad alert can never break ingestion.
        try
        {
            await alertEvaluator.EvaluateAsync(tickers, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogAlertEvaluationFailed(logger, ex);
        }

        LogSynced(logger, quotes.Count);
        return quotes.Count;
    }

    /// <summary>
    /// Backfills price history for coins that have no tick older than <paramref name="days"/> days, so charts
    /// are useful right away. Resumable: only points older than the coin's earliest existing tick are inserted,
    /// so an interrupted pass continues where it stopped on the next run. Rate-limit aware: pauses
    /// <see cref="IMarketDataProvider.HistoryRequestDelay"/> between provider requests. A failing coin is
    /// logged and skipped; it is retried on the next pass.
    /// </summary>
    public async Task<int> BackfillHistoryAsync(int maxCoins, int days, CancellationToken cancellationToken)
    {
        var cutoff = timeProvider.GetUtcNow().AddDays(-days);
        var candidates = await db
            .Coins.AsNoTracking()
            .OrderBy(c => c.Rank == null)
            .ThenBy(c => c.Rank)
            .Take(maxCoins)
            .Where(c => !db.PriceTicks.Any(t => t.CoinId == c.Id && t.Time < cutoff))
            .Select(c => new { c.Id, c.ExternalId })
            .ToListAsync(cancellationToken);

        var inserted = 0;
        foreach (var coin in candidates)
        {
            try
            {
                inserted += await BackfillCoinAsync(coin.Id, coin.ExternalId, days, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogBackfillFailed(logger, ex, coin.ExternalId);
            }

            await Task.Delay(provider.HistoryRequestDelay, timeProvider, cancellationToken);
        }

        return inserted;
    }

    private async Task<int> BackfillCoinAsync(
        Guid coinId,
        string externalId,
        int days,
        CancellationToken cancellationToken
    )
    {
        IReadOnlyList<PricePoint> points;
        try
        {
            points = await provider.GetPriceHistoryAsync(externalId, days, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            metrics.RecordProviderError();
            throw;
        }
        var earliest = await db
            .PriceTicks.Where(t => t.CoinId == coinId)
            .MinAsync(t => (DateTimeOffset?)t.Time, cancellationToken);

        var ticks = points
            .Where(p => earliest is null || p.Time < earliest)
            .DistinctBy(p => p.Time)
            .Select(p => new PriceTick(coinId, p.Time, p.PriceUsd, null))
            .ToList();

        if (ticks.Count > 0)
        {
            db.PriceTicks.AddRange(ticks);
            await db.SaveChangesAsync(cancellationToken);
            LogBackfilled(logger, ticks.Count, externalId);
        }

        return ticks.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Synced {Count} coins from the market data provider")]
    private static partial void LogSynced(ILogger logger, int count);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Price alert evaluation failed after sync; retrying on next tick"
    )]
    private static partial void LogAlertEvaluationFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Backfilled {Count} price ticks for {Coin}")]
    private static partial void LogBackfilled(ILogger logger, int count, string coin);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Backfill failed for {Coin}; will retry on the next pass")]
    private static partial void LogBackfillFailed(ILogger logger, Exception exception, string coin);
}
