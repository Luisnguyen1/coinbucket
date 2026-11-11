using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Loads the pair set from <c>trading.pairs</c> and registers each with the engine host BEFORE it starts
/// (TRD-001: the DB is the source of truth; <c>TradingEngine:Pairs</c> remains the fallback when the table
/// is empty or unreadable, e.g. pre-migration). Halted pairs are registered too — the engine must keep
/// accepting cancels for their resting orders, and recovery replays their logs.
/// </summary>
public sealed partial class TradingPairStartupRegistrar(
    IDbContextFactory<TradingDbContext> dbFactory,
    TradingEngineHost host,
    ILogger<TradingPairStartupRegistrar> logger
)
{
    public async Task RegisterFromDatabaseAsync(CancellationToken cancellationToken)
    {
        List<TradingPair> pairs;
        try
        {
            await using var db = await dbFactory.CreateDbContextAsync(cancellationToken);
            pairs = await db.Pairs.AsNoTracking().OrderBy(p => p.Symbol).ToListAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            LogLoadFailed(logger, ex);
            return; // fallback: the host uses TradingEngine:Pairs as configured
        }

        if (pairs.Count == 0)
        {
            LogNoPairs(logger);
            return;
        }

        foreach (var pair in pairs)
        {
            host.RegisterPair(ToConfig(pair));
        }

        LogRegistered(logger, pairs.Count, string.Join(",", pairs.Select(p => p.Symbol)));
    }

    internal static PairConfig ToConfig(TradingPair pair) =>
        PairConfig.Create(
            pair.Symbol,
            pair.TickSize,
            pair.StepSize,
            pair.MinNotional,
            priceScale: Math.Max(pair.BasePrecision, 8),
            quantityScale: Math.Max(pair.BasePrecision, 8)
        );

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Could not load trading pairs from the database; falling back to TradingEngine:Pairs"
    )]
    private static partial void LogLoadFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No trading pairs configured in the database; the engine uses TradingEngine:Pairs"
    )]
    private static partial void LogNoPairs(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Registered {PairCount} pair(s) from the database: {Symbols}"
    )]
    private static partial void LogRegistered(ILogger logger, int pairCount, string symbols);
}
