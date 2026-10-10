using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Contracts;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application;

internal sealed class MarketApi(IMarketDbContext db) : IMarketApi
{
    public async Task<decimal?> GetPriceUsdAsync(string slug, CancellationToken cancellationToken = default)
    {
        var normalized = slug.Trim().ToLowerInvariant();
        return await db
            .Coins.AsNoTracking()
            .Where(c => c.Slug == normalized)
            .Select(c => (decimal?)c.PriceUsd)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
