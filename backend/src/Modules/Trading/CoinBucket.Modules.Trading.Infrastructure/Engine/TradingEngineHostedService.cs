using Microsoft.Extensions.Hosting;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Boots the engine host after DI is built and drains it on shutdown. Pairs load from the database FIRST
/// (TRD-001) so <see cref="TradingEngineHost.StartAsync"/> picks them up; <c>TradingEngine:Pairs</c> remains
/// the fallback when no rows exist.
/// </summary>
public sealed class TradingEngineHostedService(TradingEngineHost host, TradingPairStartupRegistrar registrar)
    : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await registrar.RegisterFromDatabaseAsync(cancellationToken);
        await host.StartAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => host.StopAsync(cancellationToken);
}
