using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Coins;

public sealed record GetCoinBySlugQuery(string Slug) : IQuery<CoinDetailDto>;

internal sealed class GetCoinBySlugHandler(IMarketDbContext db) : IQueryHandler<GetCoinBySlugQuery, CoinDetailDto>
{
    public async Task<Result<CoinDetailDto>> Handle(GetCoinBySlugQuery query, CancellationToken cancellationToken)
    {
        var slug = query.Slug.Trim().ToLowerInvariant();
        var coin = await db
            .Coins.AsNoTracking()
            .Where(c => c.Slug == slug)
            .Select(CoinDetailDto.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        return coin is null ? MarketErrors.CoinNotFound(slug) : coin;
    }
}
