using CoinBucket.Modules.Audit.Application.Abstractions;
using CoinBucket.Modules.Identity.Contracts;

namespace CoinBucket.Modules.Audit.Infrastructure.Accounts;

/// <summary>
/// Real password check for account closure, delegated to Identity through its Contracts — replacing
/// the deny-by-default stub wired during module scaffolding.
/// </summary>
internal sealed class IdentityAccountPasswordVerifier(IIdentityApi identityApi) : IAccountPasswordVerifier
{
    public Task<bool> VerifyAsync(Guid userId, string password, CancellationToken cancellationToken = default) =>
        identityApi.VerifyPasswordAsync(userId, password, cancellationToken);
}
