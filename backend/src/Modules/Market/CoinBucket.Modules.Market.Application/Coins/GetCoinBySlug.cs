using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Coins;

public sealed record GetCoinBySlugQuery(string Slug, string Currency = "USD") : IQuery<CoinDetailDto>;

internal sealed class GetCoinBySlugHandler(IMarketDbContext db, IFxService fx)
    : IQueryHandler<GetCoinBySlugQuery, CoinDetailDto>
{
    public async Task<Result<CoinDetailDto>> Handle(GetCoinBySlugQuery query, CancellationToken cancellationToken)
    {
        var slug = query.Slug.Trim().ToLowerInvariant();
        var coin = await db
            .Coins.AsNoTracking()
            .Where(c => c.Slug == slug)
            .Select(CoinDetailDto.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        if (coin is null)
        {
            return MarketErrors.CoinNotFound(slug);
        }

        coin = coin with
        {
            Categories = await db
                .CoinCategories.AsNoTracking()
                .Where(cat => db.CoinCategoryLinks.Any(l => l.CoinId == coin.Id && l.CategoryId == cat.Id))
                .OrderBy(cat => cat.Name)
                .Select(cat => new CoinCategoryDto(cat.ExternalId, cat.Name))
                .ToListAsync(cancellationToken),
        };

        var rate = await fx.GetRateAsync(query.Currency, cancellationToken);
        if (rate.IsFailure)
        {
            return rate.Error;
        }

        return rate.Value == 1 ? coin : coin.ConvertTo(rate.Value, query.Currency.ToUpperInvariant());
    }
}
