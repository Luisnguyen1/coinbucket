using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>Class of device a session was started from (SEC-002).</summary>
public enum DeviceType
{
    Desktop,
    Mobile,
    Tablet,
    Unknown,
}

/// <summary>Why a session was revoked. Kept for the user-facing sessions list and audits.</summary>
public enum RevokedReason
{
    Logout,
    UserRevoked,
    RevokeAll,
    PasswordReset,
    TokenReuse,
    NotMe,
}

/// <summary>
/// One sign-in session. Rotating refresh tokens stay grouped under this row, with device, IP and
/// best-effort location captured at sign-in and refreshed on each use (SEC-002).
/// </summary>
public sealed class UserSession : Entity<Guid>
{
    public const int IpAddressMaxLength = 45;
    public const int UserAgentMaxLength = 512;
    public const int DeviceNameMaxLength = 256;
    public const int CountryMaxLength = 2;
    public const int CityMaxLength = 100;

    // Required by EF Core.
    private UserSession() { }

    private UserSession(
        Guid id,
        Guid userId,
        DateTimeOffset createdAt,
        string? ipAddress,
        string? userAgent,
        string? deviceName,
        DeviceType deviceType,
        string? country,
        string? city
    )
        : base(id)
    {
        UserId = userId;
        CreatedAt = createdAt;
        LastSeenAt = createdAt;
        IpAddress = Trim(ipAddress, IpAddressMaxLength);
        UserAgent = Trim(userAgent, UserAgentMaxLength);
        DeviceName = Trim(deviceName, DeviceNameMaxLength);
        DeviceType = deviceType;
        Country = Trim(country, CountryMaxLength)?.ToUpperInvariant();
        City = Trim(city, CityMaxLength);
    }

    public Guid UserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public string? DeviceName { get; private set; }

    public DeviceType DeviceType { get; private set; }

    /// <summary>ISO 3166-1 alpha-2 country code, or null when GeoIP is unavailable.</summary>
    public string? Country { get; private set; }

    public string? City { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public RevokedReason? RevokedReason { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public static UserSession Start(
        Guid userId,
        DateTimeOffset now,
        string? ipAddress,
        string? userAgent,
        string? deviceName,
        DeviceType deviceType,
        string? country,
        string? city
    ) => new(Guid.CreateVersion7(), userId, now, ipAddress, userAgent, deviceName, deviceType, country, city);

    /// <summary>Records use of the session. A blank IP keeps the address captured at sign-in.</summary>
    public void Touch(DateTimeOffset now, string? ip)
    {
        LastSeenAt = now;
        if (!string.IsNullOrWhiteSpace(ip))
        {
            IpAddress = Trim(ip, IpAddressMaxLength);
        }
    }

    public void Revoke(DateTimeOffset now, RevokedReason reason)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = now;
        RevokedReason = reason;
    }

    private static string? Trim(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
