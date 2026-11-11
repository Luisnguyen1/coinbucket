using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Fx;

/// <summary>
/// Read side of the FX feature: reads the rates table through HybridCache (tag <c>market-fx</c>, invalidated
/// after each FX sync). USD is always available with rate 1, even before the first sync.
/// </summary>
internal sealed class CachedFxService(IMarketDbContext db, HybridCache cache) : IFxService
{
    private const string CacheKey = "market:fx:snapshot";
    private static readonly string[] CacheTags = [MarketCacheTags.Fx];
    private static readonly HybridCacheEntryOptions CacheOptions = new() { Expiration = TimeSpan.FromMinutes(15) };

    public async Task<Result<FxSnapshot>> GetSnapshotAsync(CancellationToken cancellationToken)
    {
        var snapshot = await cache.GetOrCreateAsync(CacheKey, LoadAsync, CacheOptions, CacheTags, cancellationToken);
        return snapshot
            ?? new FxSnapshot("USD", new Dictionary<string, decimal> { ["USD"] = 1m }, DateTimeOffset.MinValue);
    }

    public async Task<Result<decimal>> GetRateAsync(string currency, CancellationToken cancellationToken)
    {
        var code = currency.Trim().ToUpperInvariant();

        var snapshot = await GetSnapshotAsync(cancellationToken);
        if (snapshot.IsFailure)
        {
            return snapshot.Error;
        }

        if (code == "USD")
        {
            return 1m;
        }

        if (snapshot.Value.Rates.TryGetValue(code, out var rate))
        {
            return rate;
        }

        return snapshot.Value.Rates.Count <= 1
            ? MarketErrors.FxRatesUnavailable()
            : MarketErrors.CurrencyNotSupported(code, [.. snapshot.Value.Rates.Keys.Order()]);
    }

    private async ValueTask<FxSnapshot> LoadAsync(CancellationToken cancellationToken)
    {
        var rates = await db
            .FxRates.AsNoTracking()
            .OrderBy(r => r.Currency)
            .Select(r => new
            {
                r.Currency,
                r.RatePerUsd,
                r.UpdatedAt,
            })
            .ToListAsync(cancellationToken);

        var map = rates.ToDictionary(r => r.Currency, r => r.RatePerUsd);
        map.TryAdd("USD", 1m);

        var updatedAt = rates.Count == 0 ? (DateTimeOffset?)null : rates.Max(r => r.UpdatedAt);
        return new FxSnapshot("USD", map, updatedAt ?? DateTimeOffset.MinValue);
    }
}

public sealed record GetFxRatesQuery : IQuery<FxSnapshot>;

internal sealed class GetFxRatesHandler(IFxService fx) : IQueryHandler<GetFxRatesQuery, FxSnapshot>
{
    public async Task<Result<FxSnapshot>> Handle(GetFxRatesQuery query, CancellationToken cancellationToken) =>
        await fx.GetSnapshotAsync(cancellationToken);
}
