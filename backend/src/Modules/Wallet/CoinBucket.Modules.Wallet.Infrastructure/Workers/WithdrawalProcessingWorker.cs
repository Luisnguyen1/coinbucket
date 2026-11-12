using CoinBucket.Modules.Wallet.Application.Withdrawals;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Wallet.Infrastructure.Workers;

/// <summary>
/// Withdrawal broadcast &amp; tracking worker (CUS-007): broadcasts fully approved withdrawals through
/// the custody provider, polls in-flight ones, and settles confirmed withdrawals in the ledger.
/// Leader-gated with a short Redis lease so only one replica processes withdrawals.
/// </summary>
internal sealed partial class WithdrawalProcessingWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IOptions<WalletOptions> options,
    ILogger<WithdrawalProcessingWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value.WithdrawalProcessing;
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
                    var processor = scope.ServiceProvider.GetRequiredService<WithdrawalProcessor>();
                    await processor.RunAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogTickFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Withdrawal processing worker is disabled (Wallet:WithdrawalProcessing:IntervalSeconds=0)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Withdrawal processing tick failed; will retry on next tick")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
