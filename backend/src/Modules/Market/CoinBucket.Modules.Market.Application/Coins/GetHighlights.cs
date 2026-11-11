using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Application.Coins;

/// <summary>One highlight card (gainer/loser/trending). Monetary fields are in <see cref="Currency"/>.</summary>
public sealed record HighlightCoinDto(
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal Price,
    decimal? Change24hPct,
    decimal? MarketCap,
    decimal? Volume24h,
    long? Views24h,
    string Currency = "USD"
)
{
    public HighlightCoinDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            Price = Price * ratePerUsd,
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
            Currency = currency,
        };
}

public sealed record HighlightsDto(
    IReadOnlyList<HighlightCoinDto> TopGainers,
    IReadOnlyList<HighlightCoinDto> TopLosers,
    IReadOnlyList<HighlightCoinDto> Trending,
    decimal MinVolumeFilter,
    string Currency = "USD"
)
{
    public HighlightsDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            TopGainers = [.. TopGainers.Select(c => c.ConvertTo(ratePerUsd, currency))],
            TopLosers = [.. TopLosers.Select(c => c.ConvertTo(ratePerUsd, currency))],
            Trending = [.. Trending.Select(c => c.ConvertTo(ratePerUsd, currency))],
            MinVolumeFilter = MinVolumeFilter * ratePerUsd,
            Currency = currency,
        };
}

public sealed record GetHighlightsQuery(string Currency = "USD") : IQuery<HighlightsDto>;

internal sealed class GetHighlightsValidator : AbstractValidator<GetHighlightsQuery>
{
    public GetHighlightsValidator()
    {
        RuleFor(q => q.Currency).Length(3);
    }
}

/// <summary>
/// Top gainers/losers over 24h (filtered by a configurable minimum volume to avoid illiquid noise) plus the
/// most viewed coin pages of the last 24h. Cached and refreshed after every sync (tag <c>market</c>).
/// </summary>
internal sealed class GetHighlightsHandler(
    IMarketDbContext db,
    HybridCache cache,
    IFxService fx,
    TimeProvider timeProvider,
    IOptions<MarketReadsOptions> options
) : IQueryHandler<GetHighlightsQuery, HighlightsDto>
{
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<HighlightsDto>> Handle(GetHighlightsQuery query, CancellationToken cancellationToken)
    {
        var highlights = await cache.GetOrCreateAsync(
            "market:highlights",
            LoadAsync,
            tags: CacheTags,
            cancellationToken: cancellationToken
        );
        if (highlights is null)
        {
            return Result.Success(new HighlightsDto([], [], [], 0));
        }

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        return rate.Value == 1 ? highlights : highlights.ConvertTo(rate.Value, query.Currency.ToUpperInvariant());
    }

    private async ValueTask<HighlightsDto> LoadAsync(CancellationToken cancellationToken)
    {
        var minVolume = options.Value.HighlightsMinVolumeUsd;
        var top = options.Value.HighlightsTopCount;

        var gainers = await LoadMoversAsync(top, minVolume, descending: true, cancellationToken);
        var losers = await LoadMoversAsync(top, minVolume, descending: false, cancellationToken);
        var trending = await LoadTrendingAsync(top, cancellationToken);

        return new HighlightsDto(gainers, losers, trending, minVolume);
    }

    private async Task<IReadOnlyList<HighlightCoinDto>> LoadMoversAsync(
        int top,
        decimal minVolume,
        bool descending,
        CancellationToken cancellationToken
    )
    {
        var query = db.Coins.AsNoTracking().Where(c => c.Change24hPct != null && c.Volume24hUsd >= minVolume);

        query = descending ? query.OrderByDescending(c => c.Change24hPct) : query.OrderBy(c => c.Change24hPct);

        return await query
            .Take(top)
            .Select(c => new HighlightCoinDto(
                c.Slug,
                c.Symbol,
                c.Name,
                c.ImageUrl,
                c.Rank,
                c.PriceUsd,
                c.Change24hPct,
                c.MarketCapUsd,
                c.Volume24hUsd,
                null
            ))
            .ToListAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<HighlightCoinDto>> LoadTrendingAsync(int top, CancellationToken cancellationToken)
    {
        var from = CoinViewCount.HourBucket(timeProvider.GetUtcNow().AddHours(-24));

        return await db
            .CoinViewCounts.AsNoTracking()
            .Where(v => v.Hour >= from)
            .GroupBy(v => v.CoinId)
            .Select(g => new { CoinId = g.Key, Views = g.Sum(v => v.ViewCount) })
            .OrderByDescending(x => x.Views)
            .Take(top)
            .Join(
                db.Coins,
                v => v.CoinId,
                c => c.Id,
                (v, c) =>
                    new HighlightCoinDto(
                        c.Slug,
                        c.Symbol,
                        c.Name,
                        c.ImageUrl,
                        c.Rank,
                        c.PriceUsd,
                        c.Change24hPct,
                        c.MarketCapUsd,
                        c.Volume24hUsd,
                        v.Views
                    )
            )
            .ToListAsync(cancellationToken);
    }
}
