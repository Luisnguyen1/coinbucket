namespace CoinBucket.Modules.Trading.Domain.Engine;

/// <summary>The outcome of applying one command: its sequence number and the events it produced, in order.</summary>
public sealed record EngineCommandResult(long Sequence, IReadOnlyList<EngineEvent> Events)
{
    public static readonly EngineCommandResult Empty = new(0, []);
}
