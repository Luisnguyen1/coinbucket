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

    public async Task<IReadOnlyDictionary<string, decimal>> GetPricesBySymbolUsdAsync(
        IReadOnlyCollection<string> symbols,
        CancellationToken cancellationToken = default
    )
    {
        var normalized = symbols
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Select(s => s.Trim().ToUpperInvariant())
            .Distinct()
            .ToArray();

        var rows = await db
            .Coins.AsNoTracking()
            .Where(c => normalized.Contains(c.Symbol))
            .Select(c => new { c.Symbol, c.PriceUsd })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.Symbol, r => r.PriceUsd);
    }
}
