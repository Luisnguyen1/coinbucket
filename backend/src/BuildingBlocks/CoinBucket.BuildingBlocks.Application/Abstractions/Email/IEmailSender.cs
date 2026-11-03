namespace CoinBucket.BuildingBlocks.Application.Abstractions.Email;

/// <summary>Sends one email synchronously. Request paths should enqueue through <see cref="IEmailQueue"/> instead.</summary>
public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken ct);
}
