using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// <see cref="IPairEngineRegistrar"/> implementation: boots a pair's engine loop at runtime (admin pair
/// creation) through <see cref="TradingEngineHost.TryStartPairAsync"/>. Calls are serialized so two
/// concurrent creations of the same symbol cannot double-start a loop.
/// </summary>
public sealed partial class PairEngineRegistrar(TradingEngineHost host, ILogger<PairEngineRegistrar> logger)
    : IPairEngineRegistrar
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<bool> TryStartPairAsync(
        string symbol,
        decimal tickSize,
        decimal stepSize,
        decimal minNotional,
        CancellationToken cancellationToken = default
    )
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var config = PairConfig.Create(symbol, tickSize, stepSize, minNotional);
            return await host.TryStartPairAsync(config, cancellationToken);
        }
        catch (Exception ex)
        {
            LogStartFailed(logger, symbol, ex.Message);
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to start engine loop for pair {Pair}: {Reason}")]
    private static partial void LogStartFailed(ILogger logger, string pair, string reason);
}
