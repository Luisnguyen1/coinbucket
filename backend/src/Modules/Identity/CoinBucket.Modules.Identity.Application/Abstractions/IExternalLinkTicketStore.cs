namespace CoinBucket.Modules.Identity.Application.Abstractions;

/// <summary>
/// One-time tickets that let a signed-in user link a provider account. A browser redirect cannot
/// carry the Bearer header, so the endpoint mints a short-lived ticket that the callback consumes.
/// </summary>
public interface IExternalLinkTicketStore
{
    Task<string> CreateAsync(Guid userId, string provider, TimeSpan lifetime, CancellationToken cancellationToken);

    /// <summary>Returns the user id and invalidates the ticket, or <c>null</c> when it is unknown or expired.</summary>
    Task<Guid?> ConsumeAsync(string ticket, string provider, CancellationToken cancellationToken);
}
