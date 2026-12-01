using System.Security.Cryptography;
using System.Text;
using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// One sign-in attempt (SEC-003), successful or not, kept for 90 days.
/// Raw email is never stored; only a normalized-email hash is persisted.
/// </summary>
public sealed class LoginAttempt : Entity<Guid>
{
    public const int EmailHashMaxLength = 64;
    public const int FailureReasonMaxLength = 32;
    public const int MethodMaxLength = 16;
    public const int IpAddressMaxLength = 45;
    public const int UserAgentMaxLength = 512;
    public const int DeviceNameMaxLength = 256;
    public const int CountryMaxLength = 2;
    public const int CityMaxLength = 100;

    // Required by EF Core.
    private LoginAttempt() { }

    private LoginAttempt(
        Guid id,
        Guid? userId,
        string emailHash,
        bool succeeded,
        string? failureReason,
        string method,
        string? ipAddress,
        string? userAgent,
        string? deviceName,
        string? country,
        string? city,
        Guid? sessionId,
        DateTimeOffset occurredAt
    )
        : base(id)
    {
        UserId = userId;
        EmailHash = emailHash;
        Succeeded = succeeded;
        FailureReason = failureReason;
        Method = method;
        IpAddress = Trim(ipAddress, IpAddressMaxLength);
        UserAgent = Trim(userAgent, UserAgentMaxLength);
        DeviceName = Trim(deviceName, DeviceNameMaxLength);
        Country = Trim(country, CountryMaxLength)?.ToUpperInvariant();
        City = Trim(city, CityMaxLength);
        SessionId = sessionId;
        OccurredAt = occurredAt;
    }

    public Guid? UserId { get; private set; }

    /// <summary>SHA-256 of normalized email. Raw email is never stored.</summary>
    public string EmailHash { get; private set; } = string.Empty;

    public bool Succeeded { get; private set; }

    public string? FailureReason { get; private set; }

    /// <summary>Password | Google | Passkey.</summary>
    public string Method { get; private set; } = string.Empty;

    public string? IpAddress { get; private set; }

    public string? UserAgent { get; private set; }

    public string? DeviceName { get; private set; }

    public string? Country { get; private set; }

    public string? City { get; private set; }

    public Guid? SessionId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static LoginAttempt Create(
        Guid? userId,
        string email,
        bool succeeded,
        string? failureReason,
        string method,
        string? ipAddress,
        string? userAgent,
        string? deviceName,
        string? country,
        string? city,
        Guid? sessionId,
        DateTimeOffset occurredAt
    ) =>
        new(
            Guid.CreateVersion7(),
            userId,
            HashEmail(email),
            succeeded,
            failureReason,
            method,
            ipAddress,
            userAgent,
            deviceName,
            country,
            city,
            sessionId,
            occurredAt
        );

    public static string HashEmail(string email)
    {
        var normalized = email.Trim().ToLowerInvariant();
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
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

/// <summary>Stable failure reasons stored on login attempts (SEC-003).</summary>
public static class LoginFailureReasons
{
    public const string InvalidPassword = "InvalidPassword";
    public const string LockedOut = "LockedOut";
    public const string TwoFactorFailed = "TwoFactorFailed";
    public const string Throttled = "Throttled";
    public const string UnknownUser = "UnknownUser";
}

public static class LoginMethods
{
    public const string Password = "Password";
    public const string Google = "Google";
    public const string Passkey = "Passkey";
}
