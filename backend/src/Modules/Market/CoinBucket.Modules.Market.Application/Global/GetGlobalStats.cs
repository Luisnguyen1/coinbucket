using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Global;

/// <summary>Monetary fields are in <see cref="Currency"/> (default USD); see the FX feature (LST-007).</summary>
public sealed record GlobalStatsDto(
    decimal TotalMarketCap,
    decimal TotalVolume24h,
    decimal? BtcDominancePct,
    int ActiveCoins,
    DateTimeOffset? UpdatedAt,
    string Currency = "USD"
)
{
    public GlobalStatsDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            TotalMarketCap = TotalMarketCap * ratePerUsd,
            TotalVolume24h = TotalVolume24h * ratePerUsd,
            Currency = currency,
        };
}

public sealed record GetGlobalStatsQuery(string Currency = "USD") : IQuery<GlobalStatsDto>;

/// <summary>
/// Aggregates over the coins we track (top N from the provider), so totals approximate the whole market.
/// Backlog: source true global figures from the provider's /global endpoint.
/// </summary>
internal sealed class GetGlobalStatsHandler(IMarketDbContext db, HybridCache cache, IFxService fx)
    : IQueryHandler<GetGlobalStatsQuery, GlobalStatsDto>
{
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<GlobalStatsDto>> Handle(GetGlobalStatsQuery query, CancellationToken cancellationToken)
    {
        var stats = await cache.GetOrCreateAsync(
            "market:global",
            LoadAsync,
            tags: CacheTags,
            cancellationToken: cancellationToken
        );
        if (stats is null)
        {
            return Result.Success(new GlobalStatsDto(0, 0, null, 0, null));
        }

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        return rate.Value == 1 ? stats : stats.ConvertTo(rate.Value, query.Currency.ToUpperInvariant());
    }

    private async ValueTask<GlobalStatsDto> LoadAsync(CancellationToken cancellationToken)
    {
        var totals = await db
            .Coins.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(g => new
            {
                MarketCap = g.Sum(c => c.MarketCapUsd ?? 0),
                Volume = g.Sum(c => c.Volume24hUsd ?? 0),
                Count = g.Count(),
                UpdatedAt = g.Max(c => (DateTimeOffset?)c.LastUpdatedAt),
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (totals is null)
        {
            return new GlobalStatsDto(0, 0, null, 0, null);
        }

        var btcMarketCap = await db
            .Coins.AsNoTracking()
            .Where(c => c.Slug == "bitcoin")
            .Select(c => c.MarketCapUsd)
            .SingleOrDefaultAsync(cancellationToken);

        decimal? dominance =
            btcMarketCap is { } btc && totals.MarketCap > 0 ? Math.Round(btc / totals.MarketCap * 100, 2) : null;

        return new GlobalStatsDto(totals.MarketCap, totals.Volume, dominance, totals.Count, totals.UpdatedAt);
    }
}
