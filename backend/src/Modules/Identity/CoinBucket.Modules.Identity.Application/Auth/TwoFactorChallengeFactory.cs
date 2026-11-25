using CoinBucket.Modules.Identity.Application.Abstractions;

namespace CoinBucket.Modules.Identity.Application.Auth;

/// <summary>
/// Builds the second-factor challenge issued by every step-1 sign-in (password or external provider) so
/// both paths advertise the same methods. SEC-007 adds "passkey" once the account has registered one.
/// </summary>
internal static class TwoFactorChallengeFactory
{
    internal static async Task<TwoFactorChallenge> CreateAsync(
        ITwoFactorChallengeStore store,
        IPasskeyCredentialRepository passkeys,
        Guid userId,
        CancellationToken cancellationToken
    )
    {
        var challenge = await store.CreateAsync(userId, cancellationToken);
        var methods = new List<string> { "totp", "recovery_code" };

        if ((await passkeys.ListForUserAsync(userId, cancellationToken)).Count > 0)
        {
            methods.Add("passkey");
        }

        return new TwoFactorChallenge(challenge.Token, challenge.ExpiresAt, methods);
    }
}
