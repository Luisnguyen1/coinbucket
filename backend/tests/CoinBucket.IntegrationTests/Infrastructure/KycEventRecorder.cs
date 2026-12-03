using System.Collections.Concurrent;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Kyc.Contracts;

namespace CoinBucket.IntegrationTests.Infrastructure;

/// <summary>
/// Records KYC integration events during a test so assertions can prove the status changer publishes
/// them. Registered only by <see cref="ApiFactory"/>; the queue is reset by the test that reads it.
/// </summary>
public sealed class KycEventRecorder : IIntegrationEventHandler<KycVerificationStatusChangedIntegrationEvent>
{
    private readonly ConcurrentQueue<KycVerificationStatusChangedIntegrationEvent> _events = new();

    public IReadOnlyCollection<KycVerificationStatusChangedIntegrationEvent> Events => _events.ToArray();

    public Task Handle(
        KycVerificationStatusChangedIntegrationEvent integrationEvent,
        CancellationToken cancellationToken
    )
    {
        _events.Enqueue(integrationEvent);
        return Task.CompletedTask;
    }

    public void Reset() => _events.Clear();
}
