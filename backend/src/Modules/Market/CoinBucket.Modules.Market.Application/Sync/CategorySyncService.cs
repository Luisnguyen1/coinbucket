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
    private static readonly (string Id, string Name)[] BaselineCategories =
    [
        ("layer-1", "Layer 1"),
        ("layer-2", "Layer 2"),
        ("defi", "DeFi"),
        ("stablecoins", "Stablecoins"),
        ("meme", "Meme"),
        ("ai", "Artificial Intelligence"),
    ];

    private static readonly Dictionary<string, string[]> BaselineCoinCategories = new(StringComparer.OrdinalIgnoreCase)
    {
        ["bitcoin"] = ["layer-1"],
        ["ethereum"] = ["layer-1", "defi"],
        ["tether"] = ["stablecoins"],
        ["binancecoin"] = ["layer-1"],
        ["solana"] = ["layer-1"],
        ["usd-coin"] = ["stablecoins"],
        ["ripple"] = ["layer-1"],
        ["dogecoin"] = ["meme"],
        ["tron"] = ["layer-1"],
        ["toncoin"] = ["layer-1"],
        ["cardano"] = ["layer-1"],
        ["avalanche-2"] = ["layer-1"],
        ["shiba-inu"] = ["meme"],
        ["pepe"] = ["meme"],
        ["chainlink"] = ["defi", "ai"],
        ["polkadot"] = ["layer-1", "layer-2"],
        ["near"] = ["layer-1", "ai"],
        ["uniswap"] = ["defi"],
        ["litecoin"] = ["layer-1"],
        ["sui"] = ["layer-1"],
        ["aptos"] = ["layer-1"],
        ["arbitrum"] = ["layer-2"],
        ["optimism"] = ["layer-2"],
        ["bittensor"] = ["ai"],
        ["render-token"] = ["ai"],
        ["fetch-ai"] = ["ai"],
        ["aave"] = ["defi"],
        ["dai"] = ["stablecoins", "defi"],
    };

    /// <summary>Upserts the category catalog from the provider (with baseline fallback). Returns the number of new categories.</summary>
    public async Task<int> SyncCategoriesAsync(CancellationToken cancellationToken)
    {
        IReadOnlyList<ProviderCategory> categories;
        try
        {
            categories = await provider.GetCategoriesAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LogProviderCategoriesFailed(logger, ex);
            categories = [];
        }

        var merged = new List<ProviderCategory>(categories.Count + BaselineCategories.Length);
        merged.AddRange(categories);
        foreach (var (id, name) in BaselineCategories)
        {
            merged.Add(new ProviderCategory(id, name));
        }

        var externalIds = merged.Select(c => c.ExternalId.Trim().ToLowerInvariant()).Distinct().ToList();
        var existing = await db
            .CoinCategories.Where(c => externalIds.Contains(c.ExternalId))
            .Select(c => c.ExternalId)
            .ToListAsync(cancellationToken);

        var known = existing.ToHashSet();
        var added = 0;
        foreach (var category in merged)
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

        await EnsureBaselineLinksAsync(cancellationToken);

        return added;
    }

    private async Task EnsureBaselineLinksAsync(CancellationToken cancellationToken)
    {
        var slugs = BaselineCoinCategories.Keys.ToList();
        var coins = await db
            .Coins.AsNoTracking()
            .Where(c => slugs.Contains(c.Slug) && !db.CoinCategoryLinks.Any(l => l.CoinId == c.Id))
            .Select(c => new { c.Id, c.Slug })
            .ToListAsync(cancellationToken);

        if (coins.Count == 0)
        {
            return;
        }

        var categoryIds = await db.CoinCategories.ToDictionaryAsync(
            c => c.ExternalId,
            c => c.Id,
            StringComparer.OrdinalIgnoreCase,
            cancellationToken
        );

        var linked = 0;
        foreach (var coin in coins)
        {
            if (!BaselineCoinCategories.TryGetValue(coin.Slug, out var catIds))
            {
                continue;
            }

            foreach (var catId in catIds)
            {
                if (categoryIds.TryGetValue(catId, out var id))
                {
                    db.CoinCategoryLinks.Add(new CoinCategoryLink(coin.Id, id));
                    linked++;
                }
            }
        }

        if (linked > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            await cache.RemoveByTagAsync(MarketCacheTags.Market, cancellationToken);
        }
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
            .Select(c => new
            {
                c.Id,
                c.ExternalId,
                c.Slug,
            })
            .ToListAsync(cancellationToken);

        if (candidates.Count == 0)
        {
            return 0;
        }

        var allCategories = await db
            .CoinCategories.AsNoTracking()
            .Select(c => new
            {
                c.Id,
                c.ExternalId,
                c.Name,
            })
            .ToListAsync(cancellationToken);

        var byExternalId = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        var byName = new Dictionary<string, Guid>(StringComparer.OrdinalIgnoreCase);
        foreach (var cat in allCategories)
        {
            byExternalId.TryAdd(cat.ExternalId, cat.Id);
            byName.TryAdd(cat.Name, cat.Id);
        }

        var now = timeProvider.GetUtcNow();
        foreach (var coin in candidates)
        {
            var rawIds = (await provider.GetCoinCategoryIdsAsync(coin.ExternalId, cancellationToken))
                .Select(id => id.Trim())
                .Where(id => id.Length > 0)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var matchedCategoryIds = new HashSet<Guid>();
            foreach (var raw in rawIds)
            {
                if (byExternalId.TryGetValue(raw, out var id) || byName.TryGetValue(raw, out id))
                {
                    matchedCategoryIds.Add(id);
                }
            }

            if (matchedCategoryIds.Count == 0 && BaselineCoinCategories.TryGetValue(coin.Slug, out var fallbackCats))
            {
                foreach (var fallback in fallbackCats)
                {
                    if (byExternalId.TryGetValue(fallback, out var id))
                    {
                        matchedCategoryIds.Add(id);
                    }
                }
            }

            // Tracked diff instead of ExecuteDelete+Add: a bulk delete leaves previously tracked
            // links in the identity map, so re-adding the same (CoinId, CategoryId) keys throws.
            var existingLinks = await db
                .CoinCategoryLinks.Where(l => l.CoinId == coin.Id)
                .ToListAsync(cancellationToken);
            var existingCategoryIds = existingLinks.Select(l => l.CategoryId).ToHashSet();

            db.CoinCategoryLinks.RemoveRange(existingLinks.Where(l => !matchedCategoryIds.Contains(l.CategoryId)));

            foreach (var categoryId in matchedCategoryIds.Except(existingCategoryIds))
            {
                db.CoinCategoryLinks.Add(new CoinCategoryLink(coin.Id, categoryId));
            }

            var tracked = await db.Coins.SingleAsync(c => c.Id == coin.Id, cancellationToken);
            tracked.MarkCategoriesSynced(now);
            await db.SaveChangesAsync(cancellationToken);

            LogAssignmentsSynced(logger, matchedCategoryIds.Count, coin.ExternalId);
            await Task.Delay(provider.HistoryRequestDelay, timeProvider, cancellationToken);
        }

        await cache.RemoveByTagAsync(MarketCacheTags.Market, cancellationToken);
        return candidates.Count;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Provider categories fetch failed; ensuring baseline taxonomy")]
    private static partial void LogProviderCategoriesFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Added {Count} coin categories")]
    private static partial void LogCategoriesAdded(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Synced {Count} category assignments for {Coin}")]
    private static partial void LogAssignmentsSynced(ILogger logger, int count, string coin);
}
