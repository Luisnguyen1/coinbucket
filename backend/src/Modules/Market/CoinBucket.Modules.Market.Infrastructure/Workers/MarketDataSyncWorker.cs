using CoinBucket.Modules.Market.Application.Sync;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Market.Infrastructure.Workers;

/// <summary>
/// Periodically syncs market data. Runs on every instance where <c>MarketData:EnableSync</c> is true;
/// backlog: leader election (Redis lock) so only one instance syncs when scaled out.
/// </summary>
internal sealed partial class MarketDataSyncWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<MarketDataOptions> options,
    ILogger<MarketDataSyncWorker> logger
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

        var backfilled = settings.BackfillTopCoins == 0;
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.SyncIntervalSeconds));

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var sync = scope.ServiceProvider.GetRequiredService<MarketDataSyncService>();

                await sync.SyncAsync(settings.TopCoins, stoppingToken);

                if (!backfilled)
                {
                    await sync.BackfillHistoryAsync(settings.BackfillTopCoins, settings.BackfillDays, stoppingToken);
                    backfilled = true;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSyncFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Market data sync is disabled (MarketData:EnableSync=false)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Market data sync failed; retrying on next tick")]
    private static partial void LogSyncFailed(ILogger logger, Exception exception);
}
