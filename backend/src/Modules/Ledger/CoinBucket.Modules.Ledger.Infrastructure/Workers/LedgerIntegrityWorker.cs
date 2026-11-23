using CoinBucket.Modules.Ledger.Application.Integrity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Ledger.Infrastructure.Workers;

/// <summary>
/// Background integrity worker (LED-005): hourly per-asset verification that SUM(postings) equals
/// SUM(account balances). Leader-gated with a short Redis lease so only one replica runs the check;
/// drift is CRITICAL-logged and published as LedgerIntegrityDriftedIntegrationEvent by the runner.
/// </summary>
internal sealed partial class LedgerIntegrityWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IOptions<LedgerOptions> options,
    ILogger<LedgerIntegrityWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value.Integrity;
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
                var handle = await LedgerLeaderLock.TryAcquireAsync(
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
                    var runner = scope.ServiceProvider.GetRequiredService<IntegrityCheckRunner>();
                    await runner.RunAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogCheckFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Ledger integrity worker is disabled (Ledger:Integrity:IntervalSeconds=0)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ledger integrity check failed; will retry on next tick")]
    private static partial void LogCheckFailed(ILogger logger, Exception exception);
}
