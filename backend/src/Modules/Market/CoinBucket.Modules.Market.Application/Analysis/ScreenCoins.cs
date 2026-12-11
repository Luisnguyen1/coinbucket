using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Analysis;

public sealed record ScreenCoinsQuery(
    string? RsiZone = null,
    string? MacdState = null,
    string? TrendSignal = null,
    string? LiquidityTier = null,
    string? Category = null,
    int? MinScore = null,
    string Currency = "USD",
    int Limit = 30
) : IQuery<ScreenerResponseDto>;

internal sealed class ScreenCoinsValidator : AbstractValidator<ScreenCoinsQuery>
{
    private static readonly IReadOnlySet<string> AllowedRsiZones = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "oversold",
        "neutral",
        "overbought",
    };

    private static readonly IReadOnlySet<string> AllowedMacdStates = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "bullish",
        "bearish",
        "neutral",
    };

    private static readonly IReadOnlySet<string> AllowedTrendSignals = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "strong_bullish",
        "bullish",
        "neutral",
        "bearish",
        "strong_bearish",
    };

    private static readonly IReadOnlySet<string> AllowedLiquidityTiers = new HashSet<string>(
        StringComparer.OrdinalIgnoreCase
    )
    {
        "high",
        "moderate",
        "low",
    };

    public ScreenCoinsValidator()
    {
        RuleFor(q => q.Currency).NotEmpty().Length(3);
        RuleFor(q => q.Limit).InclusiveBetween(1, 50);
        RuleFor(q => q.Category).MaximumLength(64);

        RuleFor(q => q.RsiZone)
            .Must(v => v is null || AllowedRsiZones.Contains(v.Trim()))
            .WithMessage("RsiZone must be one of: oversold, neutral, overbought.");

        RuleFor(q => q.MacdState)
            .Must(v => v is null || AllowedMacdStates.Contains(v.Trim()))
            .WithMessage("MacdState must be one of: bullish, bearish, neutral.");

        RuleFor(q => q.TrendSignal)
            .Must(v => v is null || AllowedTrendSignals.Contains(v.Trim()))
            .WithMessage("TrendSignal must be one of: strong_bullish, bullish, neutral, bearish, strong_bearish.");

        RuleFor(q => q.LiquidityTier)
            .Must(v => v is null || AllowedLiquidityTiers.Contains(v.Trim()))
            .WithMessage("LiquidityTier must be one of: high, moderate, low.");
    }
}

/// <summary>
/// Scans the top-ranked coins with deterministic technical and quantitative indicators, caching the base USD scan
/// and applying filter criteria, sorting, and FX conversion in memory.
/// </summary>
internal sealed class ScreenCoinsHandler(
    IMarketDbContext db,
    ICandleReader candleReader,
    HybridCache cache,
    IFxService fx,
    TimeProvider timeProvider
) : IQueryHandler<ScreenCoinsQuery, ScreenerResponseDto>
{
    private const int MaxScannedCoins = 40;
    private const int CandleLimit = 120;
    private const string CacheKey = "market:screener:base";

    private static readonly HybridCacheEntryOptions CacheOptions = new() { Expiration = TimeSpan.FromSeconds(60) };
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<ScreenerResponseDto>> Handle(ScreenCoinsQuery query, CancellationToken cancellationToken)
    {
        var currency = query.Currency.Trim().ToUpperInvariant();
        var rate = await fx.GetRateAsync(currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        var baseScan = await cache.GetOrCreateAsync(
            CacheKey,
            LoadBaseScanAsync,
            CacheOptions,
            CacheTags,
            cancellationToken
        );

        var rsiZone = NormalizeFilter(query.RsiZone);
        var macdState = NormalizeFilter(query.MacdState);
        var trendSignal = NormalizeFilter(query.TrendSignal);
        var liquidityTier = NormalizeFilter(query.LiquidityTier);
        var category = NormalizeFilter(query.Category);

        IEnumerable<ScreenerCoinDto> filtered = baseScan.Items;

        if (rsiZone is not null)
        {
            filtered = filtered.Where(c => string.Equals(c.RsiSignal, rsiZone, StringComparison.OrdinalIgnoreCase));
        }

        if (macdState is not null)
        {
            filtered = filtered.Where(c => string.Equals(c.MacdState, macdState, StringComparison.OrdinalIgnoreCase));
        }

        if (trendSignal is not null)
        {
            filtered = filtered.Where(c =>
                string.Equals(c.TrendSignal, trendSignal, StringComparison.OrdinalIgnoreCase)
            );
        }

        if (liquidityTier is not null)
        {
            filtered = filtered.Where(c =>
                string.Equals(c.LiquidityTier, liquidityTier, StringComparison.OrdinalIgnoreCase)
            );
        }

        if (category is not null)
        {
            filtered = filtered.Where(c =>
                c.Categories.Any(cat => string.Equals(cat, category, StringComparison.OrdinalIgnoreCase))
            );
        }

        if (query.MinScore is { } minScore)
        {
            filtered = filtered.Where(c => c.CompositeScore >= minScore);
        }

        var ordered = filtered
            .OrderByDescending(c => c.CompositeScore)
            .ThenBy(c => c.Rank ?? int.MaxValue)
            .ThenBy(c => c.Slug, StringComparer.Ordinal)
            .ToList();

        var matchedCount = ordered.Count;
        var limited = ordered.Take(query.Limit);
        var items =
            rate.Value == 1m && currency == "USD"
                ? [.. limited]
                : limited.Select(c => c.ConvertTo(rate.Value)).ToList();

        return Result.Success(
            new ScreenerResponseDto(baseScan.TotalScanned, matchedCount, items, baseScan.ComputedAt, currency)
        );
    }

    private async ValueTask<ScreenerResponseDto> LoadBaseScanAsync(CancellationToken cancellationToken)
    {
        var coins = await db
            .Coins.AsNoTracking()
            .OrderBy(c => c.Rank ?? int.MaxValue)
            .ThenBy(c => c.Slug)
            .Take(MaxScannedCoins)
            .ToListAsync(cancellationToken);

        var categoriesByCoinId = await LoadCategoriesByCoinIdAsync(coins, cancellationToken);
        var now = timeProvider.GetUtcNow();
        var items = new List<ScreenerCoinDto>(coins.Count);

        // Sequential reads because ICandleReader shares the scoped MarketDbContext.
        foreach (var coin in coins)
        {
            var candles = await candleReader.GetCandlesAsync(
                coin.Id,
                CandleInterval.OneHour,
                CandleLimit,
                cancellationToken
            );
            var analysis = QuantitativeIndicators.Analyze(coin, candles, CandleInterval.OneHour.Code, "USD", 1m, now);

            items.Add(
                new ScreenerCoinDto(
                    analysis.Slug,
                    analysis.Symbol,
                    analysis.Name,
                    coin.ImageUrl,
                    analysis.Fundamental.Rank,
                    analysis.Price,
                    analysis.Change24hPct,
                    analysis.MarketCap,
                    analysis.Volume24h,
                    analysis.Technical.Rsi14,
                    analysis.Technical.RsiSignal,
                    analysis.Technical.MacdState,
                    analysis.Quantitative.AnnualizedVolatilityPct,
                    analysis.Fundamental.LiquidityRatioPct,
                    analysis.Fundamental.LiquidityTier,
                    analysis.Fundamental.AthDrawdownPct,
                    analysis.CompositeScore,
                    analysis.TrendSignal,
                    categoriesByCoinId.GetValueOrDefault(coin.Id, [])
                )
            );
        }

        return new ScreenerResponseDto(items.Count, items.Count, items, now);
    }

    private async Task<Dictionary<Guid, IReadOnlyList<string>>> LoadCategoriesByCoinIdAsync(
        IReadOnlyList<Coin> coins,
        CancellationToken cancellationToken
    )
    {
        if (coins.Count == 0)
        {
            return [];
        }

        var coinIds = coins.Select(c => c.Id).ToList();
        var rows = await db
            .CoinCategoryLinks.AsNoTracking()
            .Where(l => coinIds.Contains(l.CoinId))
            .Join(
                db.CoinCategories.AsNoTracking(),
                l => l.CategoryId,
                cat => cat.Id,
                (l, cat) => new { l.CoinId, cat.ExternalId }
            )
            .ToListAsync(cancellationToken);

        return rows.GroupBy(x => x.CoinId)
            .ToDictionary(
                g => g.Key,
                IReadOnlyList<string> (g) =>
                    [
                        .. g.Select(x => x.ExternalId)
                            .Distinct(StringComparer.Ordinal)
                            .OrderBy(x => x, StringComparer.Ordinal),
                    ]
            );
    }

    private static string? NormalizeFilter(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim().ToLowerInvariant();
}
