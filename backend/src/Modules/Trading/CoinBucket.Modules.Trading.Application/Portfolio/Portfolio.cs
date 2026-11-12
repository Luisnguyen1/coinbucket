using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Market.Contracts;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain.Portfolio;
using CoinBucket.Modules.Trading.Domain.Projections;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Portfolio;

/// <summary>GET /api/trading/portfolio (GRW-003, PINNED FE CONTRACT): live value + 24h change + snapshot availability.</summary>
public sealed record PortfolioDto(string CurrentValueUsd, string? Change24hPct, bool SnapshotsAvailable);

public sealed record GetPortfolioQuery(Guid UserId) : IQuery<PortfolioDto>;

internal sealed class GetPortfolioHandler(
    ILedgerApi ledger,
    IMarketApi market,
    ITradingDbContext db,
    TimeProvider timeProvider
) : IQueryHandler<GetPortfolioQuery, PortfolioDto>
{
    public async Task<Result<PortfolioDto>> Handle(GetPortfolioQuery query, CancellationToken cancellationToken)
    {
        await ledger.EnsureAccountsAsync(query.UserId, cancellationToken);
        var balances = await ledger.GetBalancesAsync(query.UserId, cancellationToken);
        var currentUsd = await PortfolioValuation.ValueUsdAsync(balances, market, cancellationToken);

        var cutoff = timeProvider.GetUtcNow().AddHours(-24);
        var dayAgo = await db
            .PortfolioSnapshots.AsNoTracking()
            .Where(s => s.UserId == query.UserId && s.TakenAt <= cutoff)
            .OrderByDescending(s => s.TakenAt)
            .Select(s => new { s.TakenAt, s.TotalUsd })
            .FirstOrDefaultAsync(cancellationToken);

        string? changePct = null;
        if (dayAgo is { TotalUsd: > 0m } before)
        {
            changePct = AmountText.Format(Math.Round((currentUsd - before.TotalUsd) / before.TotalUsd * 100m, 4));
        }

        var hasSnapshots =
            dayAgo is not null
            || await db.PortfolioSnapshots.AsNoTracking().AnyAsync(s => s.UserId == query.UserId, cancellationToken);

        return new PortfolioDto(AmountText.Format(currentUsd), changePct, hasSnapshots);
    }
}

/// <summary>GET /api/trading/portfolio/history?days=30: last snapshot per UTC day, ascending.</summary>
public sealed record PortfolioHistoryPointDto(DateTimeOffset TakenAt, string TotalUsd);

public sealed record GetPortfolioHistoryQuery(Guid UserId, int Days) : IQuery<IReadOnlyList<PortfolioHistoryPointDto>>;

internal sealed class GetPortfolioHistoryHandler(ITradingDbContext db, TimeProvider timeProvider)
    : IQueryHandler<GetPortfolioHistoryQuery, IReadOnlyList<PortfolioHistoryPointDto>>
{
    private const int MaxDays = 365;

    public async Task<Result<IReadOnlyList<PortfolioHistoryPointDto>>> Handle(
        GetPortfolioHistoryQuery query,
        CancellationToken cancellationToken
    )
    {
        var days = Math.Clamp(query.Days, 1, MaxDays);
        var since = timeProvider.GetUtcNow().AddDays(-days);

        var snapshots = await db
            .PortfolioSnapshots.AsNoTracking()
            .Where(s => s.UserId == query.UserId && s.TakenAt >= since)
            .Select(s => new { s.TakenAt, s.TotalUsd })
            .ToListAsync(cancellationToken);

        // Downsample to one point per UTC day (the latest snapshot of each day) for a stable chart.
        var daily = snapshots
            .GroupBy(s => s.TakenAt.UtcDateTime.Date)
            .Select(g => new PortfolioHistoryPointDto(
                g.OrderByDescending(s => s.TakenAt).First().TakenAt,
                AmountText.Format(g.OrderByDescending(s => s.TakenAt).First().TotalUsd)
            ))
            .OrderBy(p => p.TakenAt)
            .ToList();

        return daily;
    }
}

/// <summary>Shared balance → USD valuation used by both the live read and the snapshot writer.</summary>
internal static class PortfolioValuation
{
    public static async Task<decimal> ValueUsdAsync(
        IReadOnlyList<BalanceDto> balances,
        IMarketApi market,
        CancellationToken cancellationToken
    )
    {
        var symbols = balances.Select(b => b.AssetCode).Distinct().ToArray();
        var prices = await market.GetPricesBySymbolUsdAsync(symbols, cancellationToken);

        decimal total = 0m;
        foreach (var balance in balances)
        {
            prices.TryGetValue(balance.AssetCode, out var price); // unlisted assets value at 0
            total += (balance.Available + balance.Locked) * price;
        }

        return total;
    }
}

/// <summary>
/// Captures one portfolio snapshot per user (GRW-003). Discovery: the Ledger API cannot enumerate users,
/// so the worker snapshots users with trading activity in the last 30 days (distinct users in
/// <c>trading.orders</c>) — that set covers everyone the exchange can value. Users are snapshotted at most
/// once per pass-interval; a pass with no balances writes nothing.
/// </summary>
public sealed class PortfolioSnapshotService(
    ITradingDbContext db,
    ILedgerApi ledger,
    IMarketApi market,
    TimeProvider timeProvider
)
{
    private static readonly TimeSpan ActivityWindow = TimeSpan.FromDays(30);

    /// <summary>User ids with any order activity inside the 30-day window.</summary>
    public async Task<IReadOnlyList<Guid>> GetActiveUsersAsync(CancellationToken cancellationToken) =>
        await db
            .Orders.AsNoTracking()
            .Where(o => o.UpdatedAt >= timeProvider.GetUtcNow() - ActivityWindow)
            .Select(o => o.UserId)
            .Distinct()
            .ToListAsync(cancellationToken);

    /// <summary>Writes a snapshot for <paramref name="userId"/> unless one exists newer than <paramref name="minAge"/>.</summary>
    public async Task<bool> CaptureAsync(Guid userId, TimeSpan minAge, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var fresh = await db
            .PortfolioSnapshots.AsNoTracking()
            .AnyAsync(s => s.UserId == userId && s.TakenAt >= now - minAge, cancellationToken);
        if (fresh)
        {
            return false;
        }

        await ledger.EnsureAccountsAsync(userId, cancellationToken);
        var balances = await ledger.GetBalancesAsync(userId, cancellationToken);
        if (balances.All(b => b.Available == 0m && b.Locked == 0m))
        {
            return false;
        }

        var symbols = balances.Select(b => b.AssetCode).Distinct().ToArray();
        var prices = await market.GetPricesBySymbolUsdAsync(symbols, cancellationToken);

        var assets = new List<PortfolioAssetSnapshot>(balances.Count);
        decimal total = 0m;
        foreach (var balance in balances)
        {
            prices.TryGetValue(balance.AssetCode, out var price);
            var amount = balance.Available + balance.Locked;
            var value = amount * price;
            total += value;
            assets.Add(new PortfolioAssetSnapshot(balance.AssetCode, amount, price, value));
        }

        db.PortfolioSnapshots.Add(PortfolioSnapshot.Create(userId, now, total, assets));
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
