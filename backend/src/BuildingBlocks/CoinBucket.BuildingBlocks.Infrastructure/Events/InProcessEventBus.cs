using CoinBucket.BuildingBlocks.Application.Events;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace CoinBucket.BuildingBlocks.Infrastructure.Events;

/// <summary>
/// Dispatches integration events to handlers in the same process, sequentially, within the caller's scope.
/// Not durable: if a handler fails the publisher sees the exception. Replace with an outbox before
/// money-moving flows depend on cross-module events.
/// </summary>
internal sealed partial class InProcessEventBus(IServiceProvider serviceProvider, ILogger<InProcessEventBus> logger)
    : IEventBus
{
    public async Task PublishAsync<TEvent>(TEvent integrationEvent, CancellationToken cancellationToken = default)
        where TEvent : IIntegrationEvent
    {
        var handlers = serviceProvider.GetServices<IIntegrationEventHandler<TEvent>>().ToArray();
        if (handlers.Length == 0)
        {
            LogNoHandlers(typeof(TEvent).Name);
        }

        foreach (var handler in handlers)
        {
            await handler.Handle(integrationEvent, cancellationToken);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Integration event {EventName} published with no registered handlers"
    )]
    private partial void LogNoHandlers(string eventName);
}
