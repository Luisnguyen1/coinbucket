namespace CoinBucket.Modules.Identity.Application.Abstractions;

public interface IApiKeySecurityNotifier
{
    Task NotifyCreatedAsync(Guid userId, string email, string label, CancellationToken cancellationToken);
    Task NotifyUpdatedAsync(Guid userId, string email, string label, CancellationToken cancellationToken);
    Task NotifyRevokedAsync(Guid userId, string email, string label, CancellationToken cancellationToken);
}
