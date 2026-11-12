using CoinBucket.Modules.Wallet.Application.Reconciliation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Wallet.Infrastructure.Workers;

/// <summary>
/// Reconciliation worker (RCN-001): hourly comparison of the simulated custody balance against the
/// ledger expectation per asset. Drift is CRITICAL-logged and published as a
/// WalletReconciliationDriftedIntegrationEvent by the runner. Leader-gated.
/// </summary>
internal sealed partial class ReconciliationWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IOptions<WalletOptions> options,
    ILogger<ReconciliationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value.Reconciliation;
        if (settings.IntervalSeconds == 0)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.IntervalSeconds));

        do
        {
            try
            {
                var handle = await WalletLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    settings.Leadership.LockKey,
                    TimeSpan.FromSeconds(settings.Leadership.LeaseSeconds),
                    stoppingToken
                );

                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var runner = scope.ServiceProvider.GetRequiredService<ReconciliationRunner>();
                    var report = await runner.RunAsync(stoppingToken);
                    if (report.Healthy)
                    {
                        LogRunHealthy(logger, report.Items.Count, report.DurationMs);
                    }
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogRunFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Reconciliation run healthy ({ItemCount} assets, {DurationMs} ms)"
    )]
    private static partial void LogRunHealthy(ILogger logger, int itemCount, int durationMs);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Reconciliation worker is disabled (Wallet:Reconciliation:IntervalSeconds=0)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Reconciliation run failed; will retry on next tick")]
    private static partial void LogRunFailed(ILogger logger, Exception exception);
}
