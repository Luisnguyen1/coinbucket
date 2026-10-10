using CoinBucket.BuildingBlocks.Application.Events;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.BuildingBlocks.Infrastructure.Events;

/// <summary>
/// Dispatches integration events to handlers in the same process, sequentially, within the caller's scope.
/// Not durable: if a handler fails the publisher sees the exception. Replace with an outbox before
/// money-moving flows depend on cross-module events.
/// </summary>
internal sealed class InProcessEventBus(IServiceProvider serviceProvider) : IEventBus
{
    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        foreach (var handler in serviceProvider.GetServices<IIntegrationEventHandler<TEvent>>())
        {
            await handler.Handle(integrationEvent, cancellationToken);
        }
    }
}
