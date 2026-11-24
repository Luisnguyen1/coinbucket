namespace CoinBucket.BuildingBlocks.Application.Abstractions.Email;

/// <summary>Hands an email to the background dispatcher without waiting for SMTP.</summary>
public interface IEmailQueue
{
    ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct);
}
