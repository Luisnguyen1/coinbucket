using CoinBucket.Modules.Trading.Domain.Fees;
using CoinBucket.Modules.Trading.Domain.Portfolio;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Trading.Application.Abstractions;

/// <summary>
/// The Trading module's unit of work for the projection tables (TRD-001/002/005). Handlers query with LINQ
/// directly; the engine's own persistence (command log, snapshots) stays behind its dedicated stores.
/// </summary>
public interface ITradingDbContext
{
    DbSet<TradingPair> Pairs { get; }

    DbSet<FeeTier> FeeTiers { get; }

    DbSet<UserFeeTier> UserFeeTiers { get; }

    DbSet<OrderRecord> Orders { get; }

    DbSet<TradeExecutionRecord> TradeExecutions { get; }

    DbSet<PortfolioSnapshot> PortfolioSnapshots { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
