using System.Collections.Concurrent;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

/// <summary>Captures emails in memory for integration tests and local development. Not durable.</summary>
public sealed class InMemoryEmailSender : IEmailSender
{
    public ConcurrentQueue<EmailMessage> Messages { get; } = new();

    public Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        Messages.Enqueue(message);
        return Task.CompletedTask;
    }
}
