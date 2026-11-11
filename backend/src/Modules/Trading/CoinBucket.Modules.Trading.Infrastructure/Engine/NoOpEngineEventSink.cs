using CoinBucket.Modules.Trading.Contracts;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// Default sink used until the next wave (projections, settlement, SignalR fan-out) registers a real one.
/// Replaced by registering another <see cref="IEngineEventSink"/> singleton AFTER the module call — keep
/// this TryAdd-based so consumers can override.
/// </summary>
public sealed class NoOpEngineEventSink : IEngineEventSink
{
    public ValueTask HandleAsync(EngineEventBatch batch, CancellationToken cancellationToken = default) =>
        ValueTask.CompletedTask;
}
