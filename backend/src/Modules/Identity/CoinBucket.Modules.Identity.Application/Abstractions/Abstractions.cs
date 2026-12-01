using CoinBucket.Modules.Identity.Domain.Users;
using ApiKeyEntity = CoinBucket.Modules.Identity.Domain.ApiKeys.ApiKey;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>A freshly generated refresh token: <see cref="Raw"/> goes to the client once, <see cref="Hash"/> is stored.</summary>
public sealed record RefreshTokenValue(string Raw, string Hash);

public interface ITokenService
{
    TimeSpan RefreshTokenLifetime { get; }

    /// <summary>Access token carrying the "sid" claim of the session it belongs to (SEC-002).</summary>
    AccessToken CreateAccessToken(User user, Guid sessionId);

    /// <summary>
    /// Access token with an explicit "amr" (authentication method references) claim, e.g.
    /// ["pwd", "webauthn"] for a password + passkey sign-in or ["webauthn"] for passwordless.
    /// </summary>
    AccessToken CreateAccessToken(User user, Guid sessionId, IReadOnlyList<string> authenticationMethods);

    RefreshTokenValue CreateRefreshToken();

    string HashRefreshToken(string rawToken);
}

/// <summary>A pending two-factor sign-in: which user it belongs to and how many codes were already rejected.</summary>
public sealed record TwoFactorChallengeState(Guid UserId, int Attempts);

/// <summary>A freshly created two-factor challenge; the raw token is returned to the client once.</summary>
public sealed record TwoFactorChallengeValue(string Token, DateTimeOffset ExpiresAt);

/// <summary>
/// Server-side store for the short-lived challenge issued after a correct password when the account has
/// 2FA enabled (SEC-001). The token is random, stored hashed and consumed exactly once; five failed codes
/// destroy the challenge. Implementations use Redis with a five-minute TTL.
/// </summary>
public interface ITwoFactorChallengeStore
{
    /// <summary>Maximum number of rejected codes before the challenge is destroyed.</summary>
    int MaxAttempts { get; }

    Task<TwoFactorChallengeValue> CreateAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>Returns the stored challenge without consuming it, or null when absent/expired.</summary>
    Task<TwoFactorChallengeState?> GetAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>
    /// Records one failed attempt. Returns the updated state, or null when the challenge was destroyed
    /// because <see cref="MaxAttempts"/> was reached.
    /// </summary>
    Task<TwoFactorChallengeState?> IncrementAttemptsAsync(string token, CancellationToken cancellationToken = default);

    /// <summary>Atomically removes the challenge so it can never be replayed.</summary>
    Task ConsumeAsync(string token, CancellationToken cancellationToken = default);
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

    /// <summary>Revokes every refresh token of one session (SEC-002).</summary>
    Task RevokeForSessionAsync(Guid sessionId, DateTimeOffset now, CancellationToken cancellationToken);

    /// <summary>
    /// Revokes every refresh token and every session of the user, recording <paramref name="reason"/> on
    /// sessions. Returns the ids of the revoked sessions; the session in <paramref name="exceptSessionId"/>
    /// (when supplied) is kept alive.
    /// </summary>
    Task<IReadOnlyList<Guid>> RevokeAllForUserAsync(
        Guid userId,
        DateTimeOffset now,
        RevokedReason reason,
        Guid? exceptSessionId,
        CancellationToken cancellationToken
    );

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>Persists sign-in sessions (SEC-002). Shares the module DbContext with the token repositories.</summary>
public interface IUserSessionRepository
{
    Task<UserSession?> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<UserSession?> GetForUserAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    /// <summary>Sessions that are not revoked and still have an active refresh token, newest activity first.</summary>
    Task<IReadOnlyList<UserSession>> GetActiveForUserAsync(Guid userId, CancellationToken cancellationToken);

    void Add(UserSession session);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

/// <summary>
/// Server-side denylist of revoked sessions (SEC-002). An access token is rejected as soon as its
/// <c>sid</c> is present, even while the JWT itself is still within its lifetime. Entries expire after
/// the access-token lifetime plus a safety margin, so the list stays small.
/// </summary>
public interface ISessionRevocationList
{
    Task RevokeAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeManyAsync(IEnumerable<Guid> sessionIds, CancellationToken cancellationToken = default);

    Task<bool> IsRevokedAsync(Guid sessionId, CancellationToken cancellationToken = default);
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

    Task<(IReadOnlyList<LoginAttempt> Items, int TotalCount)> GetHistoryAsync(
        Guid userId,
        DateTimeOffset since,
        int page,
        int pageSize,
        CancellationToken cancellationToken
    );

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IKnownDeviceRepository
{
    Task<bool> HasAnyForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<KnownDevice?> GetAsync(Guid userId, string deviceHash, CancellationToken cancellationToken);

    void Add(KnownDevice device);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}

public interface IApiKeyRepository
{
    Task<ApiKeyEntity?> GetAsync(Guid id, Guid userId, CancellationToken cancellationToken);

    Task<ApiKeyEntity?> GetByKeyIdAsync(string keyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<ApiKeyEntity>> ListForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<int> CountActiveForUserAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken);

    void Add(ApiKeyEntity key);

    Task SaveChangesAsync(CancellationToken cancellationToken);
}
