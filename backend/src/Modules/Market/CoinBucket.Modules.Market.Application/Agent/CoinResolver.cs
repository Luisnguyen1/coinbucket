using CoinBucket.Modules.Market.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Market.Application.Agent;

public sealed record ResolvedCoin(
    Guid Id,
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal PriceUsd,
    decimal? Change24hPct
)
{
    public AgentCoinCard ToCard(string? trendSignal = null, int? compositeScore = null) =>
        new(
            Slug,
            Symbol,
            Name,
            ImageUrl,
            AgentJson.Price(PriceUsd),
            AgentJson.Round(Change24hPct),
            Rank,
            trendSignal,
            compositeScore
        );
}

/// <summary>
/// Turns what a model (or a user) calls a coin — slug, ticker, "$ticker" or name — into a listed coin.
/// Tickers resolve to the best-ranked coin, so "SOL" means Solana rather than a low-cap namesake.
/// </summary>
internal sealed class CoinResolver(IMarketDbContext db)
{
    public async Task<ResolvedCoin?> ResolveAsync(string? input, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var term = input.Trim().TrimStart('$').Trim();
        if (term.Length is 0 or > 128)
        {
            return null;
        }

        var lower = term.ToLowerInvariant();
        var upper = term.ToUpperInvariant();
        var slugified = lower.Replace(' ', '-');
        var coins = db.Coins.AsNoTracking();

        return await coins
                .Where(c => c.Slug == lower || c.Slug == slugified)
                .Select(Projection)
                .FirstOrDefaultAsync(cancellationToken)
            ?? await coins
                .Where(c => c.Symbol == upper)
                .OrderBy(c => c.Rank == null)
                .ThenBy(c => c.Rank)
                .Select(Projection)
                .FirstOrDefaultAsync(cancellationToken)
            ?? await coins
                .Where(c => c.Name.ToLower() == lower)
                .OrderBy(c => c.Rank == null)
                .ThenBy(c => c.Rank)
                .Select(Projection)
                .FirstOrDefaultAsync(cancellationToken)
            ?? await coins
                .Where(c => c.Name.ToLower().Contains(lower))
                .OrderBy(c => c.Rank == null)
                .ThenBy(c => c.Rank)
                .Select(Projection)
                .FirstOrDefaultAsync(cancellationToken);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Domain.Coins.Coin, ResolvedCoin>> Projection =
        c => new ResolvedCoin(c.Id, c.Slug, c.Symbol, c.Name, c.ImageUrl, c.Rank, c.PriceUsd, c.Change24hPct);
}
