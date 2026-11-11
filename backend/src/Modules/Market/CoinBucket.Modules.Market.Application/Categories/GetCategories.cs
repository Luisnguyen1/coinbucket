using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Domain;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Categories;

/// <summary>Category with aggregate market stats. Monetary fields are in <see cref="Currency"/>.</summary>
public sealed record CategorySummaryDto(
    string Id,
    string Name,
    int CoinCount,
    decimal MarketCap,
    decimal Volume24h,
    decimal? Change24hPct,
    string Currency = "USD"
)
{
    public CategorySummaryDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
            Currency = currency,
        };
}

public sealed record CategoryDetailDto(
    string Id,
    string Name,
    int CoinCount,
    decimal MarketCap,
    decimal Volume24h,
    decimal? Change24hPct,
    IReadOnlyList<CoinSummaryDto> Coins,
    string Currency = "USD"
)
{
    public CategoryDetailDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
            Coins = [.. Coins.Select(c => c.ConvertTo(ratePerUsd, currency))],
            Currency = currency,
        };
}

public sealed record GetCategoriesQuery(string Currency = "USD") : IQuery<IReadOnlyList<CategorySummaryDto>>;

internal sealed class GetCategoriesValidator : AbstractValidator<GetCategoriesQuery>
{
    public GetCategoriesValidator()
    {
        RuleFor(q => q.Currency).Length(3);
    }
}

/// <summary>
/// All categories with aggregate market cap, 24h volume and market-cap-weighted 24h change.
/// Categories without any coins yet are not listed (they appear once the assignment sync links coins).
/// </summary>
internal sealed class GetCategoriesHandler(IMarketDbContext db, HybridCache cache, IFxService fx)
    : IQueryHandler<GetCategoriesQuery, IReadOnlyList<CategorySummaryDto>>
{
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<IReadOnlyList<CategorySummaryDto>>> Handle(
        GetCategoriesQuery query,
        CancellationToken cancellationToken
    )
    {
        var categories = await cache.GetOrCreateAsync(
            "market:categories",
            LoadAsync,
            tags: CacheTags,
            cancellationToken: cancellationToken
        );
        if (categories is null)
        {
            return Result.Success<IReadOnlyList<CategorySummaryDto>>([]);
        }

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        IReadOnlyList<CategorySummaryDto> converted =
            rate.Value == 1
                ? categories
                : [.. categories.Select(c => c.ConvertTo(rate.Value, query.Currency.ToUpperInvariant()))];
        return Result.Success(converted);
    }

    private async ValueTask<IReadOnlyList<CategorySummaryDto>> LoadAsync(CancellationToken cancellationToken)
    {
        // Members are fetched with just the aggregate-relevant columns (a category has at most TopCoins
        // members) and the mcap-weighted 24h change is computed in memory: SQL numeric multiplication
        // produces scale-36 values that overflow System.Decimal on read.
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
                (x, c) => new CategoryMember(x.ExternalId, x.Name, c.MarketCapUsd, c.Volume24hUsd, c.Change24hPct)
            )
            .ToListAsync(cancellationToken);

        return
        [
            .. rows.GroupBy(x => (x.ExternalId, x.Name))
                .Select(g => new CategorySummaryDto(
                    g.Key.ExternalId,
                    g.Key.Name,
                    g.Count(),
                    g.Sum(x => x.MarketCapUsd ?? 0),
                    g.Sum(x => x.Volume24hUsd ?? 0),
                    WeightedChange(g)
                ))
                .OrderByDescending(c => c.MarketCap),
        ];
    }

    /// <summary>Market-cap-weighted average 24h change; null when no member has both values.</summary>
    internal static decimal? WeightedChange(IEnumerable<CategoryMember> members)
    {
        var weighted = members.Where(m => m.Change24hPct is not null && m.MarketCapUsd is > 0).ToList();

        var weight = weighted.Sum(m => m.MarketCapUsd!.Value);
        return weight == 0
            ? null
            : Math.Round(weighted.Sum(m => m.Change24hPct!.Value * m.MarketCapUsd!.Value) / weight, 2);
    }

    internal sealed record CategoryMember(
        string ExternalId,
        string Name,
        decimal? MarketCapUsd,
        decimal? Volume24hUsd,
        decimal? Change24hPct
    );
}

public sealed record GetCategoryQuery(string Id, string Currency = "USD") : IQuery<CategoryDetailDto>;

internal sealed class GetCategoryValidator : AbstractValidator<GetCategoryQuery>
{
    public GetCategoryValidator()
    {
        RuleFor(q => q.Id).NotEmpty().MaximumLength(64);
        RuleFor(q => q.Currency).Length(3);
    }
}

/// <summary>One category with aggregate stats plus its top coins (by rank). 404 for unknown ids.</summary>
internal sealed class GetCategoryHandler(IMarketDbContext db, HybridCache cache, IFxService fx)
    : IQueryHandler<GetCategoryQuery, CategoryDetailDto>
{
    private const int MaxCoins = 50;
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<CategoryDetailDto>> Handle(GetCategoryQuery query, CancellationToken cancellationToken)
    {
        var id = query.Id.Trim().ToLowerInvariant();
        var detail = await cache.GetOrCreateAsync(
            $"market:category:{id}",
            async ct => await LoadAsync(id, ct),
            tags: CacheTags,
            cancellationToken: cancellationToken
        );
        if (detail is null)
        {
            return MarketErrors.CategoryNotFound(id);
        }

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        return rate.Value == 1 ? detail : detail.ConvertTo(rate.Value, query.Currency.ToUpperInvariant());
    }

    private async ValueTask<CategoryDetailDto?> LoadAsync(string id, CancellationToken cancellationToken)
    {
        var category = await db
            .CoinCategories.AsNoTracking()
            .Where(cat => cat.ExternalId == id)
            .Select(cat => new
            {
                cat.Id,
                cat.ExternalId,
                cat.Name,
            })
            .SingleOrDefaultAsync(cancellationToken);

        if (category is null)
        {
            return null;
        }

        var coins = db
            .Coins.AsNoTracking()
            .Where(c => db.CoinCategoryLinks.Any(l => l.CoinId == c.Id && l.CategoryId == category.Id))
            .OrderBy(c => c.Rank == null)
            .ThenBy(c => c.Rank);

        var summaries = await coins.Take(MaxCoins).Select(CoinSummaryDto.Projection).ToListAsync(cancellationToken);

        // Aggregates computed in memory over the members (see GetCategoriesHandler.LoadAsync note on
        // numeric overflow with SQL multiplication).
        var members = await coins
            .Select(c => new
            {
                c.MarketCapUsd,
                c.Volume24hUsd,
                c.Change24hPct,
            })
            .ToListAsync(cancellationToken);

        return new CategoryDetailDto(
            category.ExternalId,
            category.Name,
            members.Count,
            members.Sum(m => m.MarketCapUsd ?? 0),
            members.Sum(m => m.Volume24hUsd ?? 0),
            GetCategoriesHandler.WeightedChange([
                .. members.Select(m => new GetCategoriesHandler.CategoryMember(
                    "",
                    "",
                    m.MarketCapUsd,
                    m.Volume24hUsd,
                    m.Change24hPct
                )),
            ]),
            summaries
        );
    }
}
