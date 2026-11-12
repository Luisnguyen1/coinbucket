using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Application.Deposits;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Wallet.Infrastructure.Workers;

/// <summary>
/// Simulated deposit worker (CUS-004): every ~20 s invents incoming transactions for a small set of
/// addressed users and advances every pending deposit by one confirmation, crediting the ledger at
/// the required count. Leader-gated with a short Redis lease; enabled by default only in Development
/// (force with <c>Wallet:DepositSimulation:Enabled</c>).
/// </summary>
internal sealed partial class SimulatedDepositWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IOptions<WalletOptions> options,
    IHostEnvironment environment,
    ILogger<SimulatedDepositWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value.DepositSimulation;
        var enabled = settings.Enabled ?? environment.IsDevelopment();
        if (!enabled || settings.IntervalSeconds == 0)
        {
            LogDisabled(logger, environment.EnvironmentName, settings.Enabled);
            return;
        }

        var simulation = new DepositSimulationSettings(
            settings.MaxDepositsPerPoll,
            settings.MinAmount,
            settings.MaxAmount
        );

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
                    var processor = scope.ServiceProvider.GetRequiredService<DepositProcessor>();
                    await processor.GenerateSimulatedIncomingAsync(simulation, stoppingToken);
                    await processor.ProcessConfirmationsAsync(stoppingToken);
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
        Message = "Simulated deposit worker is disabled (environment={Environment}, Wallet:DepositSimulation:Enabled={Forced})"
    )]
    private static partial void LogDisabled(ILogger logger, string environment, bool? forced);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Simulated deposit tick failed; will retry on next tick")]
    private static partial void LogTickFailed(ILogger logger, Exception exception);
}
