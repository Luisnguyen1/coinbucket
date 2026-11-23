using CoinBucket.Modules.Trading.Application.Portfolio;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Locking;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Trading.Infrastructure.Workers;

/// <summary>
/// Hourly portfolio snapshot pass (GRW-003), leader-gated on Redis so one instance snapshots in a
/// multi-replica deployment. Per pass: discover users with order activity in the last 30 days (the ledger
/// cannot enumerate users — see <see cref="PortfolioSnapshotService"/>), then capture each user whose
/// latest snapshot is older than the pass interval. A failing user is logged and skipped; the next pass
/// retries. Manual/external holdings are deferred and not captured.
/// </summary>
internal sealed partial class PortfolioSnapshotWorker(
    IServiceScopeFactory scopeFactory,
    IDbContextFactory<TradingDbContext> dbFactory,
    IConnectionMultiplexer redis,
    IOptions<TradingEngineOptions> options,
    ILogger<PortfolioSnapshotWorker> logger
) : BackgroundService
{
    private const string LockKey = "coinbucket:trading:portfolio-snapshots";

    private static readonly TimeSpan TickInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var nextRun = DateTimeOffset.UtcNow; // one pass right after boot, then on cadence
        var scheduledInterval = TimeSpan.Zero; // the interval nextRun was computed with
        using var timer = new PeriodicTimer(TickInterval);
        do
        {
            // Re-read every tick: the interval is hot-adjustable (ops, tests) without a restart, and a
            // change reschedules the next pass immediately instead of waiting out the old cadence.
            var interval = TimeSpan.FromSeconds(options.Value.Portfolio.SnapshotIntervalSeconds);
            if (interval <= TimeSpan.Zero)
            {
                LogDisabled(logger);
                continue;
            }

            var reschedule = interval != scheduledInterval;
            if (DateTimeOffset.UtcNow < nextRun && !reschedule)
            {
                continue;
            }

            nextRun = DateTimeOffset.UtcNow + interval;
            scheduledInterval = interval;
            try
            {
                var lease = interval + interval + TimeSpan.FromSeconds(30);
                var handle = await TradingLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    LockKey,
                    lease,
                    stoppingToken
                );
                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    await RunPassAsync(interval, stoppingToken);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                LogPassFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunPassAsync(TimeSpan interval, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var cutoff = DateTimeOffset.UtcNow - TimeSpan.FromDays(options.Value.Portfolio.ActivityWindowDays);

        // Same discovery query as PortfolioSnapshotService but through the factory context (no scope needed).
        var users = await db
            .Orders.AsNoTracking()
            .Where(o => o.UpdatedAt >= cutoff)
            .Select(o => o.UserId)
            .Distinct()
            .ToListAsync(ct);

        if (users.Count == 0)
        {
            return;
        }

        var captured = 0;
        foreach (var userId in users)
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var snapshots = scope.ServiceProvider.GetRequiredService<PortfolioSnapshotService>();
                if (await snapshots.CaptureAsync(userId, interval, ct))
                {
                    captured++;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LogUserFailed(logger, ex, userId);
            }
        }

        if (captured > 0)
        {
            LogCaptured(logger, captured, users.Count);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Portfolio snapshots are disabled (interval = 0)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Captured {Captured}/{Users} portfolio snapshots")]
    private static partial void LogCaptured(ILogger logger, int captured, int users);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Portfolio snapshot failed for user {UserId}; retrying next pass"
    )]
    private static partial void LogUserFailed(ILogger logger, Exception exception, Guid userId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Portfolio snapshot pass failed; retrying on next tick")]
    private static partial void LogPassFailed(ILogger logger, Exception exception);
}
