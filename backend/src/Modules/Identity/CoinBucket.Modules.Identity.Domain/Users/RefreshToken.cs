using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A long-lived credential used to obtain new access tokens. Only a SHA-256 hash is stored.
/// Tokens are single-use: every refresh revokes the old token and issues a new one, and presenting a
/// revoked token revokes the user's whole token family (reuse detection). Each row points at a
/// <see cref="UserSession"/>, which owns the device/IP metadata; on rotation the replacement keeps the
/// same session id and inherits the display metadata of the token it replaces (SEC-002).
/// </summary>
public sealed class RefreshToken : Entity<Guid>
{
    // Required by EF Core.
    private RefreshToken() { }

    private RefreshToken(
        Guid id,
        Guid userId,
        Guid sessionId,
        string tokenHash,
        DateTimeOffset createdAt,
        DateTimeOffset expiresAt,
        DeviceMetadata? device
    )
        : base(id)
    {
        UserId = userId;
        SessionId = sessionId;
        TokenHash = tokenHash;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
        DeviceName = device?.DeviceName;
        Browser = device?.Browser;
        Os = device?.Os;
        IpAddress = device?.Ip;
        UserAgentFingerprint = device?.UserAgentFingerprint;
    }

    public Guid UserId { get; private set; }

    /// <summary>The session this token belongs to. All rotated tokens share one session id (SEC-002).</summary>
    public Guid SessionId { get; private set; }

    public string TokenHash { get; private set; } = string.Empty;

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? ReplacedByTokenId { get; private set; }

    /// <summary>Human-readable device label parsed from the User-Agent, e.g. "Windows PC".</summary>
    public string? DeviceName { get; private set; }

    public string? Browser { get; private set; }

    public string? Os { get; private set; }

    public string? IpAddress { get; private set; }

    /// <summary>Stable hash of the normalized User-Agent used for new-device detection (SEC-003).</summary>
    public string? UserAgentFingerprint { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public static RefreshToken Issue(
        Guid userId,
        Guid sessionId,
        string tokenHash,
        DateTimeOffset now,
        TimeSpan lifetime,
        DeviceMetadata? device = null
    ) => new(Guid.CreateVersion7(), userId, sessionId, tokenHash, now, now.Add(lifetime), device);

    public bool IsActive(DateTimeOffset now) => !IsRevoked && now < ExpiresAt;

    public void Revoke(DateTimeOffset now, Guid? replacedByTokenId = null)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = now;
        ReplacedByTokenId = replacedByTokenId;
    }
}

/// <summary>Device context captured at sign-in and attached to the session's refresh tokens.</summary>
public sealed record DeviceMetadata(
    string? DeviceName,
    string? Browser,
    string? Os,
    string? Ip,
    string? UserAgentFingerprint
);
