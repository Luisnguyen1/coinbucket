using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Market.Application.Coins;

public sealed record GetCoinsQuery(int Page = 1, int PageSize = 50, string? Sort = null, string? Search = null)
    : IQuery<PagedResult<CoinSummaryDto>>;

public static class CoinSort
{
    public const string Rank = "rank";
    public const string PriceDesc = "price_desc";
    public const string PriceAsc = "price_asc";
    public const string ChangeDesc = "change_desc";
    public const string ChangeAsc = "change_asc";
    public const string VolumeDesc = "volume_desc";
    public const string MarketCapDesc = "market_cap_desc";

    public static readonly IReadOnlySet<string> All = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        Rank,
        PriceDesc,
        PriceAsc,
        ChangeDesc,
        ChangeAsc,
        VolumeDesc,
        MarketCapDesc,
    };
}

internal sealed class GetCoinsValidator : AbstractValidator<GetCoinsQuery>
{
    public GetCoinsValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 250);
        RuleFor(q => q.Search).MaximumLength(64);
        RuleFor(q => q.Sort)
            .Must(s => s is null || CoinSort.All.Contains(s))
            .WithMessage($"Sort must be one of: {string.Join(", ", CoinSort.All)}.");
    }
}

internal sealed class GetCoinsHandler(IMarketDbContext db, HybridCache cache)
    : IQueryHandler<GetCoinsQuery, PagedResult<CoinSummaryDto>>
{
    private static readonly HybridCacheEntryOptions CacheOptions = new() { Expiration = TimeSpan.FromMinutes(5) };
    private static readonly string[] CacheTags = [MarketCacheTags.Market];

    public async Task<Result<PagedResult<CoinSummaryDto>>> Handle(
        GetCoinsQuery query,
        CancellationToken cancellationToken
    )
    {
        var sort = query.Sort?.ToLowerInvariant() ?? CoinSort.Rank;
        var search = query.Search?.Trim().ToLowerInvariant();
        var key = $"market:coins:{query.Page}:{query.PageSize}:{sort}:{search}";

        return await cache.GetOrCreateAsync(
            key,
            ct => LoadAsync(query.Page, query.PageSize, sort, search, ct),
            CacheOptions,
            CacheTags,
            cancellationToken
        );
    }

    private async ValueTask<PagedResult<CoinSummaryDto>> LoadAsync(
        int page,
        int pageSize,
        string sort,
        string? search,
        CancellationToken cancellationToken
    )
    {
        var coins = db.Coins.AsNoTracking();

        if (!string.IsNullOrEmpty(search))
        {
            coins = coins.Where(c => c.Name.ToLower().Contains(search) || c.Symbol.ToLower().Contains(search));
        }

        var total = await coins.CountAsync(cancellationToken);
        var items = await ApplySort(coins, sort)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(CoinSummaryDto.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<CoinSummaryDto>(items, page, pageSize, total);
    }

    private static IQueryable<Coin> ApplySort(IQueryable<Coin> coins, string sort) =>
        sort switch
        {
            CoinSort.PriceDesc => coins.OrderByDescending(c => c.PriceUsd),
            CoinSort.PriceAsc => coins.OrderBy(c => c.PriceUsd),
            CoinSort.ChangeDesc => coins.OrderBy(c => c.Change24hPct == null).ThenByDescending(c => c.Change24hPct),
            CoinSort.ChangeAsc => coins.OrderBy(c => c.Change24hPct == null).ThenBy(c => c.Change24hPct),
            CoinSort.VolumeDesc => coins.OrderBy(c => c.Volume24hUsd == null).ThenByDescending(c => c.Volume24hUsd),
            CoinSort.MarketCapDesc => coins.OrderBy(c => c.MarketCapUsd == null).ThenByDescending(c => c.MarketCapUsd),
            _ => coins.OrderBy(c => c.Rank == null).ThenBy(c => c.Rank).ThenBy(c => c.Name),
        };
}
