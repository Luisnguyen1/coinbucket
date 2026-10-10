namespace CoinBucket.BuildingBlocks.Application.Events;

/// <summary>
/// A fact published by one module for other modules. Integration events live in a module's
/// <c>.Contracts</c> project, which is the only project other modules may reference.
/// </summary>
public interface IIntegrationEvent
{
    Guid Id { get; }

    DateTimeOffset OccurredAt { get; }
}

public interface IIntegrationEventHandler<in TEvent>
    where TEvent : IIntegrationEvent
{
    Task Handle(TEvent integrationEvent, CancellationToken cancellationToken);
}

/// <summary>
/// Publishes integration events. The current implementation dispatches in-process;
/// swap it for a transactional outbox + message broker when modules are extracted into services.
/// </summary>
public interface IEventBus
{
    Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent;
}
