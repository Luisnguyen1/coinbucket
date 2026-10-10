namespace CoinBucket.BuildingBlocks.Domain;

/// <summary>Something that happened inside a module's domain. Handled in-process by the same module.</summary>
public interface IDomainEvent
{
    DateTimeOffset OccurredAt { get; }
}
