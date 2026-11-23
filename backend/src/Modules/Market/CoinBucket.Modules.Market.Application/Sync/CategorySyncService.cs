using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Application.Sync;

/// <summary>
/// Syncs the category catalog (upsert by provider id) and per-coin category assignments. Assignments are
/// fetched a bounded number of coins per pass (rate-limit aware) and refreshed on an interval; the pass is
/// idempotent and resumable — a coin is retried until its <c>CategoriesSyncedAt</c> is set.
/// </summary>
public sealed partial class CategorySyncService(
    IMarketDbContext db,
    IMarketDataProvider provider,
    HybridCache cache,
    TimeProvider timeProvider,
    ILogger<CategorySyncService> logger
)
{
    /// <summary>Upserts the category catalog from the provider. Returns the number of new categories.</summary>
    public async Task<int> SyncCategoriesAsync(CancellationToken cancellationToken)
    {
        var categories = await provider.GetCategoriesAsync(cancellationToken);
        if (categories.Count == 0)
        {
            return 0;
        }

        var externalIds = categories.Select(c => c.ExternalId.Trim().ToLowerInvariant()).Distinct().ToList();
        var existing = await db
            .CoinCategories.Where(c => externalIds.Contains(c.ExternalId))
            .Select(c => c.ExternalId)
            .ToListAsync(cancellationToken);

        var known = existing.ToHashSet();
        var added = 0;
        foreach (var category in categories)
        {
            var id = category.ExternalId.Trim().ToLowerInvariant();
            if (known.Add(id))
            {
                db.CoinCategories.Add(new CoinCategory(Guid.CreateVersion7(), id, category.Name));
                added++;
            }
        }

        if (added > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            await cache.RemoveByTagAsync(MarketCacheTags.Market, cancellationToken);
            LogCategoriesAdded(logger, added);
        }

        return added;
    }

    /// <summary>
    /// Assigns categories to at most <paramref name="maxCoins"/> coins whose assignments are missing or older
    /// than <paramref name="refreshInterval"/>. Respects the provider's rate limit between requests.
    /// </summary>
    public async Task<int> SyncCoinAssignmentsAsync(
        int maxCoins,
        TimeSpan refreshInterval,
        CancellationToken cancellationToken
    )
    {
        var staleBefore = timeProvider.GetUtcNow().Add(-refreshInterval);
        var candidates = await db
            .Coins.AsNoTracking()
            .Where(c => c.CategoriesSyncedAt == null || c.CategoriesSyncedAt < staleBefore)
            .OrderBy(c => c.CategoriesSyncedAt != null)
            .ThenBy(c => c.Rank == null)
            .ThenBy(c => c.Rank)
            .Take(maxCoins)
            .Select(c => new { c.Id, c.ExternalId })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return 0;
        }

        var categoryIds = await db.CoinCategories.ToDictionaryAsync(c => c.ExternalId, c => c.Id, cancellationToken);

        var now = timeProvider.GetUtcNow();
        foreach (var coin in candidates)
        {
            var externalIds = (await provider.GetCoinCategoryIdsAsync(coin.ExternalId, cancellationToken))
                .Select(id => id.Trim().ToLowerInvariant())
                .Distinct()
                .ToList();

            await db.CoinCategoryLinks.Where(l => l.CoinId == coin.Id).ExecuteDeleteAsync(cancellationToken);

            foreach (var externalId in externalIds)
            {
                if (categoryIds.TryGetValue(externalId, out var categoryId))
                {
                    db.CoinCategoryLinks.Add(new CoinCategoryLink(coin.Id, categoryId));
                }
            }

            var tracked = await db.Coins.SingleAsync(c => c.Id == coin.Id, cancellationToken);
            tracked.MarkCategoriesSynced(now);
            await db.SaveChangesAsync(cancellationToken);

            LogAssignmentsSynced(logger, externalIds.Count, coin.ExternalId);
            await Task.Delay(provider.HistoryRequestDelay, timeProvider, cancellationToken);
        }

        await cache.RemoveByTagAsync(MarketCacheTags.Market, cancellationToken);
        return candidates.Count;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Added {Count} coin categories")]
    private static partial void LogCategoriesAdded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Synced {Count} category assignments for {Coin}")]
    private static partial void LogAssignmentsSynced(ILogger logger, int count, string coin);
}
