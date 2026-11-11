using Microsoft.Extensions.Hosting;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>Boots the engine host after DI is built (recovery runs here) and drains it on shutdown.</summary>
public sealed class TradingEngineHostedService(TradingEngineHost host) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => host.StartAsync(cancellationToken);

    public Task StopAsync(CancellationToken cancellationToken) => host.StopAsync(cancellationToken);
}
