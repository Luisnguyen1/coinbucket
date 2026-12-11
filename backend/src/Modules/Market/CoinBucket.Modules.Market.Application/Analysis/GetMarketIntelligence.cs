using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Analysis;

public sealed record GetMarketIntelligenceQuery(string Currency = "USD") : IQuery<MarketIntelligenceDto>;

internal sealed class GetMarketIntelligenceValidator : AbstractValidator<GetMarketIntelligenceQuery>
{
    public GetMarketIntelligenceValidator()
    {
        RuleFor(q => q.Currency).NotEmpty().Length(3);
    }
}

/// <summary>
/// Aggregates deterministic market sentiment, breadth, liquidity leaders, and sector performance from live DB state.
/// </summary>
internal sealed class GetMarketIntelligenceHandler(
    IMarketDbContext db,
    ICandleReader candleReader,
    HybridCache cache,
    IFxService fx,
    TimeProvider timeProvider
) : IQueryHandler<GetMarketIntelligenceQuery, MarketIntelligenceDto>
{
    private const decimal BreadthNeutralBandPct = 0.05m;
    private const decimal LiquidityLeaderMinMarketCapUsd = 50_000_000m;
    private const int MaxLiquidityLeaders = 8;
    private const int MaxSectors = 12;
    private const int BtcCandleLimit = 120;

    private static readonly HybridCacheEntryOptions CacheOptions = new() { Expiration = TimeSpan.FromSeconds(30) };
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<MarketIntelligenceDto>> Handle(
        GetMarketIntelligenceQuery query,
        CancellationToken cancellationToken
    )
    {
        var intelligence = await cache.GetOrCreateAsync(
            "market:intelligence",
            LoadAsync,
            CacheOptions,
            CacheTags,
            cancellationToken
        );

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        var currency = query.Currency.Trim().ToUpperInvariant();
        return Result.Success(
            rate.Value == 1m && currency == "USD" ? intelligence : intelligence.ConvertTo(rate.Value, currency)
        );
    }

    private async ValueTask<MarketIntelligenceDto> LoadAsync(CancellationToken cancellationToken)
    {
        var coins = await db
            .Coins.AsNoTracking()
            .Select(c => new CoinRow(
                c.Id,
                c.Slug,
                c.Symbol,
                c.Name,
                c.ImageUrl,
                c.PriceUsd,
                c.Change24hPct,
                c.MarketCapUsd,
                c.Volume24hUsd
            ))
            .ToListAsync(cancellationToken);

        var breadth = ComputeBreadth(coins);

        var btc = coins.FirstOrDefault(c => c.Slug == "bitcoin");
        decimal? btcRsi14 = null;
        decimal? btcVolatilityPct = null;

        if (btc is not null)
        {
            var btcCandles = await candleReader.GetCandlesAsync(
                btc.Id,
                CandleInterval.OneHour,
                BtcCandleLimit,
                cancellationToken
            );
            if (btcCandles.Count > 0)
            {
                var closes = btcCandles.OrderBy(c => c.Time).Select(c => c.Close).ToList();
                (btcRsi14, _) = QuantitativeIndicators.ComputeRsi14(closes);
                btcVolatilityPct = QuantitativeIndicators.ComputeAnnualizedVolatilityPct(
                    closes,
                    CandleInterval.OneHour.Code
                );
            }
        }

        var totalMarketCapUsd = coins.Sum(c => c.MarketCapUsd ?? 0m);
        var totalVolume24hUsd = coins.Sum(c => c.Volume24hUsd ?? 0m);

        var (sentimentIndex, sentimentRegime, breakdown) = QuantitativeIndicators.ComputeMarketSentiment(
            breadth.TotalCoins,
            breadth.AdvancersPct,
            btcRsi14,
            btc?.Change24hPct,
            breadth.WeightedChange24hPct,
            btcVolatilityPct,
            totalMarketCapUsd,
            totalVolume24hUsd
        );

        var liquidityLeaders = ComputeLiquidityLeaders(coins);
        var sectors = await LoadSectorsAsync(cancellationToken);

        return new MarketIntelligenceDto(
            sentimentIndex,
            sentimentRegime,
            breakdown,
            breadth,
            liquidityLeaders,
            sectors,
            timeProvider.GetUtcNow()
        );
    }

    private static MarketBreadthDto ComputeBreadth(IReadOnlyList<CoinRow> coins)
    {
        var totalCoins = coins.Count;
        if (totalCoins == 0)
        {
            return new MarketBreadthDto(0, 0, 0, 0, 0m, null);
        }

        var advancers = 0;
        var decliners = 0;
        var unchanged = 0;

        foreach (var coin in coins)
        {
            if (coin.Change24hPct is > BreadthNeutralBandPct)
            {
                advancers++;
            }
            else if (coin.Change24hPct is < -BreadthNeutralBandPct)
            {
                decliners++;
            }
            else
            {
                unchanged++;
            }
        }

        var advancersPct = Math.Round((decimal)advancers / totalCoins * 100m, 2);
        var weightedChange = ComputeWeightedChange(coins.Select(c => (c.MarketCapUsd, c.Change24hPct)));

        return new MarketBreadthDto(totalCoins, advancers, decliners, unchanged, advancersPct, weightedChange);
    }

    private static IReadOnlyList<LiquidityLeaderDto> ComputeLiquidityLeaders(IReadOnlyList<CoinRow> coins) =>
        [
            .. coins
                .Where(c => c.MarketCapUsd >= LiquidityLeaderMinMarketCapUsd && c.Volume24hUsd > 0m)
                .Select(c => new { Coin = c, RatioPct = c.Volume24hUsd!.Value / c.MarketCapUsd!.Value * 100m })
                .OrderByDescending(x => x.RatioPct)
                .ThenByDescending(x => x.Coin.Volume24hUsd)
                .ThenBy(x => x.Coin.Slug, StringComparer.Ordinal)
                .Take(MaxLiquidityLeaders)
                .Select(x => new LiquidityLeaderDto(
                    x.Coin.Slug,
                    x.Coin.Symbol,
                    x.Coin.Name,
                    x.Coin.ImageUrl,
                    x.Coin.PriceUsd,
                    x.Coin.Change24hPct,
                    x.Coin.MarketCapUsd!.Value,
                    x.Coin.Volume24hUsd!.Value,
                    Math.Round(x.RatioPct, 2)
                )),
        ];

    private async Task<IReadOnlyList<SectorPerformanceDto>> LoadSectorsAsync(CancellationToken cancellationToken)
    {
        // Compute market-cap-weighted change in memory to avoid SQL numeric scale-36 overflow.
        var rows = await db
            .CoinCategoryLinks.AsNoTracking()
            .Join(
                db.CoinCategories.AsNoTracking(),
                l => l.CategoryId,
                cat => cat.Id,
                (l, cat) =>
                    new
                    {
                        l.CoinId,
                        cat.ExternalId,
                        cat.Name,
                    }
            )
            .Join(
                db.Coins.AsNoTracking(),
                x => x.CoinId,
                c => c.Id,
                (x, c) => new SectorRow(x.ExternalId, x.Name, c.MarketCapUsd, c.Volume24hUsd, c.Change24hPct)
            )
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.GroupBy(x => (x.ExternalId, x.Name))
                .Select(g => new SectorPerformanceDto(
                    g.Key.ExternalId,
                    g.Key.Name,
                    g.Count(),
                    g.Sum(x => x.MarketCapUsd ?? 0m),
                    g.Sum(x => x.Volume24hUsd ?? 0m),
                    ComputeWeightedChange(g.Select(x => (x.MarketCapUsd, x.Change24hPct)))
                ))
                .OrderByDescending(s => s.MarketCap)
                .ThenBy(s => s.Id, StringComparer.Ordinal)
                .Take(MaxSectors),
        ];
    }

    private static decimal? ComputeWeightedChange(IEnumerable<(decimal? MarketCapUsd, decimal? Change24hPct)> rows)
    {
        decimal weightedSum = 0m;
        decimal totalWeight = 0m;

        foreach (var (marketCap, change24h) in rows)
        {
            if (marketCap is > 0m && change24h is { } chg)
            {
                weightedSum += chg * marketCap.Value;
                totalWeight += marketCap.Value;
            }
        }

        return totalWeight == 0m ? null : Math.Round(weightedSum / totalWeight, 2);
    }

    private sealed record CoinRow(
        Guid Id,
        string Slug,
        string Symbol,
        string Name,
        string? ImageUrl,
        decimal PriceUsd,
        decimal? Change24hPct,
        decimal? MarketCapUsd,
        decimal? Volume24hUsd
    );

    private sealed record SectorRow(
        string ExternalId,
        string Name,
        decimal? MarketCapUsd,
        decimal? Volume24hUsd,
        decimal? Change24hPct
    );
}
