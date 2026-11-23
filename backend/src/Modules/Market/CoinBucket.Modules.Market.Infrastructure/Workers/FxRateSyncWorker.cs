using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Sync;
using CoinBucket.Modules.Market.Infrastructure.Locking;
using CoinBucket.Modules.Market.Infrastructure.Providers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Infrastructure.Workers;

/// <summary>
/// Refreshes fiat FX rates (LST-007) at a configurable interval (default: hourly). Gated by its own Redis
/// leader lock so only one replica syncs (MKT-005). If the live provider fails, the fixed offline rates are
/// used so currency conversion keeps working.
/// </summary>
internal sealed partial class FxRateSyncWorker(
    IServiceScopeFactory scopeFactory,
    RedisDistributedLock leaderLock,
    FixedFxRateProvider fallbackRates,
    IOptions<MarketDataOptions> options,
    ILogger<FxRateSyncWorker> logger
) : BackgroundService
{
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
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.Fx.SyncIntervalSeconds));

        RedisLockHandle? handle = null;

        do
        {
            if (handle is not null && !handle.IsHeld)
            {
                await handle.DisposeAsync();
                handle = null;
            }

            handle ??= await leaderLock.TryAcquireAsync(settings.Leadership.FxLockKey, lease, renew);

            if (handle is not null)
            {
                try
                {
                    await SyncOnceAsync(settings, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    LogSyncFailed(logger, ex);
                }
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));

        if (handle is not null)
        {
            await handle.DisposeAsync();
        }
    }

    private async Task SyncOnceAsync(MarketDataOptions settings, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var sync = services.GetRequiredService<FxSyncService>();

        try
        {
            await sync.SyncAsync(
                services.GetRequiredService<IFxRateProvider>(),
                settings.Fx.Currencies,
                cancellationToken
            );
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogFellBackToFixedRates(logger, ex);
            await sync.SyncAsync(fallbackRates, settings.Fx.Currencies, cancellationToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "FX rate sync is disabled (MarketData:EnableSync=false)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "FX rate sync failed; will retry on next tick")]
    private static partial void LogSyncFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Live FX rates unavailable; falling back to fixed rates")]
    private static partial void LogFellBackToFixedRates(ILogger logger, Exception exception);
}
