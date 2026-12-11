using CoinBucket.Modules.Market.Application.Sync;
using CoinBucket.Modules.Market.Infrastructure.Database;
using CoinBucket.Modules.Market.Infrastructure.Locking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Infrastructure.Workers;

/// <summary>
/// Periodically syncs market data (MKT-002) plus its auxiliary jobs:
/// historical backfill (MKT-004) and category sync (LST-004) run in the background so they never block the
/// live sync, and retention policies are applied once (MKT-006).
/// Single-instance ingestion (MKT-005): a Redis lock (SET NX PX, renewed by a background timer) elects one
/// leader; non-leaders idle and take over within one sync interval if the leader dies.
/// </summary>
internal sealed partial class MarketDataSyncWorker(
    IServiceScopeFactory scopeFactory,
    RedisDistributedLock leaderLock,
    IOptions<MarketDataOptions> options,
    ILogger<MarketDataSyncWorker> logger
) : BackgroundService
{
    private int _auxiliaryRunning;
    private bool _maintenanceApplied;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.EnableSync)
        {
            LogDisabled(logger);
            return;
        }

        var lease = TimeSpan.FromSeconds(settings.Leadership.LeaseSeconds);
        var renew = TimeSpan.FromSeconds(settings.Leadership.RenewSeconds);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.SyncIntervalSeconds));

        RedisLockHandle? handle = null;

        do
        {
            handle = await RunTickAsync(handle, settings, lease, renew, stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));

        if (handle is not null)
        {
            await handle.DisposeAsync();
        }
    }

    private async Task<RedisLockHandle?> RunTickAsync(
        RedisLockHandle? handle,
        MarketDataOptions settings,
        TimeSpan lease,
        TimeSpan renew,
        CancellationToken stoppingToken
    )
    {
        if (handle is not null && !handle.IsHeld)
        {
            // Lease lost mid-flight (Redis unreachable, expiry): drop it and contend again on this tick.
            await handle.DisposeAsync();
            handle = null;
        }

        if (handle is null)
        {
            handle = await leaderLock.TryAcquireAsync(settings.Leadership.SyncLockKey, lease, renew);
            if (handle is null)
            {
                LogNotLeader(logger);
                return null;
            }

            LogBecameLeader(logger);
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var services = scope.ServiceProvider;
            var sync = services.GetRequiredService<MarketDataSyncService>();

            await sync.SyncAsync(settings.TopCoins, stoppingToken);

            if (!_maintenanceApplied)
            {
                await services
                    .GetRequiredService<TimescaleMaintenance>()
                    .ApplyRetentionAsync(settings.Retention.RawTickRetentionDays, stoppingToken);
                _maintenanceApplied = true;
            }

            StartAuxiliaryWork(settings, stoppingToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogSyncFailed(logger, ex);
        }

        return handle;
    }

    /// <summary>
    /// Backfill and category assignments are rate-limited at the provider, so they run off the sync loop's
    /// critical path; the previous pass must finish before the next starts. Losing leadership mid-pass is
    /// harmless: backfill only inserts ticks older than a coin's earliest tick, so work never duplicates.
    /// </summary>
    private void StartAuxiliaryWork(MarketDataOptions settings, CancellationToken stoppingToken)
    {
        if (
            (settings.BackfillTopCoins == 0 && settings.CategoryCoinsPerSync == 0)
            || Volatile.Read(ref _auxiliaryRunning) == 1
        )
        {
            return;
        }

        Interlocked.Exchange(ref _auxiliaryRunning, 1);
        _ = Task.Run(async () =>
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var services = scope.ServiceProvider;

                var categories = services.GetRequiredService<CategorySyncService>();
                await categories.SyncCategoriesAsync(stoppingToken);

                if (settings.BackfillTopCoins > 0)
                {
                    await services
                        .GetRequiredService<MarketDataSyncService>()
                        .BackfillHistoryAsync(settings.BackfillTopCoins, settings.BackfillDays, stoppingToken);
                }

                if (settings.CategoryCoinsPerSync > 0)
                {
                    await categories.SyncCoinAssignmentsAsync(
                        settings.CategoryCoinsPerSync,
                        settings.CategoryRefreshInterval,
                        stoppingToken
                    );
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogAuxiliaryFailed(logger, ex);
            }
            finally
            {
                Volatile.Write(ref _auxiliaryRunning, 0);
            }
        });
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Market data sync is disabled (MarketData:EnableSync=false)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Another instance is the market sync leader; standing by")]
    private static partial void LogNotLeader(ILogger logger);

    [LoggerMessage(Level = LogLevel.Information, Message = "Became the market sync leader")]
    private static partial void LogBecameLeader(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Market data sync failed; retrying on next tick")]
    private static partial void LogSyncFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Market data auxiliary work (backfill/categories) failed; retrying on next cycle"
    )]
    private static partial void LogAuxiliaryFailed(ILogger logger, Exception exception);
}
