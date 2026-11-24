using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>A freshly generated refresh token: <see cref="Raw"/> goes to the client once, <see cref="Hash"/> is stored.</summary>
public sealed record RefreshTokenValue(string Raw, string Hash);

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }

    /// <summary>Lifetime of the short-lived two-factor sign-in ticket issued when 2FA is enabled.</summary>
    TimeSpan TwoFactorTicketLifetime { get; }

    AccessToken CreateAccessToken(User user);

    /// <summary>
    /// Access token with an explicit "amr" (authentication method references) claim, e.g.
    /// ["pwd", "webauthn"] for a password + passkey sign-in or ["webauthn"] for passwordless.
    /// </summary>
    AccessToken CreateAccessToken(User user, IReadOnlyList<string> authenticationMethods);

    /// <summary>
    /// Short-lived (default 5 minutes) proof that step 1 of a 2FA login (password) succeeded. Uses a
    /// separate audience so it can never be replayed as a full access token.
    /// </summary>
    AccessToken CreateTwoFactorTicket(User user);

    /// <summary>Returns the user id when the ticket is valid, otherwise null.</summary>
    Task<Guid?> ValidateTwoFactorTicketAsync(string ticket);

    RefreshTokenValue CreateRefreshToken();

    string HashRefreshToken(string rawToken);
}

/// <summary>
/// Symmetric protection (AES-GCM via ASP.NET Core Data Protection) for at-rest secrets that must be
/// recoverable, e.g. TOTP shared secrets and API key HMAC secrets.
/// </summary>
public interface ISecretProtector
{
    string Protect(string plain);

    /// <summary>Returns null when the payload cannot be unprotected (wrong key, corrupted data).</summary>
    string? TryUnprotect(string cipher);
}

/// <summary>
/// Checks a candidate password against the Have I Been Pwned corpus using the k-anonymity range API.
/// Implementations must fail open (return false) on network errors so offline development works.
/// </summary>
public interface IBreachedPasswordChecker
{
    Task<bool> IsBreachedAsync(string password, CancellationToken cancellationToken);
}

/// <summary>
/// Prevents TOTP code replay within a short window (SEC-001). Implementations use Redis SET NX with a
/// 90-second TTL keyed by user + code.
/// </summary>
public interface ITotpReplayGuard
{
    /// <summary>Returns true when the code has not been used before (and records it); false on replay.</summary>
    Task<bool> TryConsumeAsync(Guid userId, string code, CancellationToken cancellationToken = default);
}

public interface IRefreshTokenRepository
{
    Task<RefreshToken?> GetByHashAsync(string tokenHash, CancellationToken cancellationToken);

    Task<RefreshToken?> GetByIdAsync(Guid id, CancellationToken cancellationToken);

    Task<IReadOnlyList<RefreshToken>> GetActiveForUserAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Number of active (unrevoked, unexpired) sessions for the user.</summary>
    Task<int> CountActiveForUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(RefreshToken token);

    Task RevokeAllForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IRecoveryCodeRepository
{
    Task<IReadOnlyList<RecoveryCode>> GetUnusedForUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(RecoveryCode code);

    void RemoveRange(IEnumerable<RecoveryCode> codes);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface ILoginAttemptRepository
{
    void Add(LoginAttempt attempt);

    /// <summary>True when the user has ever signed in successfully from this device fingerprint.</summary>
    Task<bool> HasSuccessfulLoginFromDeviceAsync(Guid userId, string fingerprint, CancellationToken cancellationToken);

    /// <summary>Timestamp of the user's most recent successful sign-in, when any.</summary>
    Task<DateTimeOffset?> GetLastSuccessfulLoginAsync(Guid userId, CancellationToken cancellationToken);

    Task<(IReadOnlyList<LoginAttempt> Items, int TotalCount)> GetHistoryAsync(
        Guid userId,
        DateTimeOffset since,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    );

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IApiKeyRepository
{
    Task<ApiKey?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    Task<ApiKey?> GetByKeyIdAsync(string keyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ApiKey>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(ApiKey key);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
