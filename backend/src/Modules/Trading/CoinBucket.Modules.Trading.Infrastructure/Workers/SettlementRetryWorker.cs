using CoinBucket.Modules.Trading.Domain.Orders;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Locking;
using CoinBucket.Modules.Trading.Infrastructure.Projections;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Trading.Infrastructure.Workers;

/// <summary>
/// Sweeps consequences a failed or crashed projection batch left behind (TRD-005 exactly-once): trades with
/// <c>settled_at IS NULL</c> re-settle (ledger idempotency key trade:{tradeId} makes repeats safe), and
/// terminal orders with a nonzero tracked lock get their remainder released. Leader-gated on Redis so one
/// replica runs the sweep in multi-instance deployments.
/// </summary>
internal sealed partial class SettlementRetryWorker(
    IDbContextFactory<TradingDbContext> dbFactory,
    TradeSettlementService settlement,
    IConnectionMultiplexer redis,
    IOptions<TradingEngineOptions> options,
    ILogger<SettlementRetryWorker> logger
) : BackgroundService
{
    private const string LockKey = "coinbucket:trading:settlement-sweep";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = options.Value.SettlementRetryIntervalSeconds;
        if (intervalSeconds <= 0)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds));
        do
        {
            try
            {
                var handle = await TradingLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    LockKey,
                    TimeSpan.FromSeconds(intervalSeconds * 2),
                    stoppingToken
                );
                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    await SweepAsync(stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogSweepFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SweepAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        var pairs = await db.Pairs.AsNoTracking().ToDictionaryAsync(p => p.Symbol, p => PairSettlementInfo.From(p), ct);

        var unsettled = await db
            .TradeExecutions.Where(t => t.SettledAt == null)
            .OrderBy(t => t.ExecutedAt)
            .Take(100)
            .ToListAsync(ct);
        foreach (var trade in unsettled)
        {
            if (pairs.TryGetValue(trade.Pair, out var pair))
            {
                await settlement.SettleAsync(db, trade, pair, ct);
            }
        }

        var unreleased = await db
            .Orders.Where(o =>
                (
                    o.Status == OrderStatus.Filled
                    || o.Status == OrderStatus.Canceled
                    || o.Status == OrderStatus.Rejected
                    || o.Status == OrderStatus.Expired
                ) && (o.LockedQuote > 0m || o.LockedBase > 0m)
            )
            .Take(100)
            .ToListAsync(ct);
        foreach (var order in unreleased)
        {
            if (pairs.TryGetValue(order.Pair, out var pair))
            {
                await settlement.ReleaseRemainingAsync(db, order, pair, ct);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Settlement sweep failed; retrying on next tick")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception);
}
