using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Market.Application.Sync;

/// <summary>
/// Upserts FX rates (units per 1 USD) for the supported currencies from a rate provider and invalidates
/// the cached snapshot. Callers decide which provider to use (live API vs fixed offline fallback).
/// </summary>
public sealed partial class FxSyncService(
    IMarketDbContext db,
    HybridCache cache,
    TimeProvider timeProvider,
    ILogger<FxSyncService> logger
)
{
    public async Task<int> SyncAsync(
        IFxRateProvider provider,
        IReadOnlyCollection<string> currencies,
        CancellationToken cancellationToken
    )
    {
        var rates = await provider.GetRatesPerUsdAsync(cancellationToken);
        var now = timeProvider.GetUtcNow();

        var wanted = new HashSet<string>(currencies.Select(c => c.Trim().ToUpperInvariant()), StringComparer.Ordinal)
        {
            "USD",
        };

        var existing = await db.FxRates.ToListAsync(cancellationToken);

        var known = existing.ToDictionary(r => r.Currency);
        var changed = 0;

        foreach (var currency in wanted)
        {
            if (!rates.TryGetValue(currency, out var rate) || rate <= 0)
            {
                continue; // Keep whatever is stored; USD is always written below.
            }

            if (known.TryGetValue(currency, out var stored))
            {
                stored.Update(rate, now);
            }
            else
            {
                db.FxRates.Add(new FxRate(currency, rate, now));
            }

            changed++;
        }

        if (changed > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            await cache.RemoveByTagAsync(MarketCacheTags.Fx, cancellationToken);
            LogSynced(logger, changed);
        }

        return changed;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Synced {Count} FX rates")]
    private static partial void LogSynced(ILogger logger, int count);
}
