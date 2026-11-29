using System.Security.Cryptography;
using System.Text;
using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A device the user has successfully signed in from before (SEC-003). First successful sign-in on a
/// new hash triggers a "new device" alert; the first ever device is recorded silently.
/// </summary>
public sealed class KnownDevice : Entity<Guid>
{
    public const int DeviceHashLength = 64;

    // Required by EF Core.
    private KnownDevice() { }

    private KnownDevice(Guid id, Guid userId, string deviceHash, DateTimeOffset seenAt)
        : base(id)
    {
        UserId = userId;
        DeviceHash = deviceHash;
        FirstSeenAt = seenAt;
        LastSeenAt = seenAt;
    }

    public Guid UserId { get; private set; }

    public string DeviceHash { get; private set; } = string.Empty;

    public DateTimeOffset FirstSeenAt { get; private set; }

    public DateTimeOffset LastSeenAt { get; private set; }

    public static KnownDevice Create(Guid userId, string deviceHash, DateTimeOffset seenAt) =>
        new(Guid.CreateVersion7(), userId, deviceHash, seenAt);

    /// <summary>
    /// Spec hash: SHA-256(uaFamily|osFamily|deviceType|country).
    /// </summary>
    public static string ComputeHash(string uaFamily, string osFamily, string deviceType, string country)
    {
        var normalized = $"{Normalize(uaFamily)}|{Normalize(osFamily)}|{Normalize(deviceType)}|{Normalize(country)}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
    }

    public void Touch(DateTimeOffset seenAt) => LastSeenAt = seenAt;

    private static string Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "unknown" : value.Trim().ToLowerInvariant();
}
