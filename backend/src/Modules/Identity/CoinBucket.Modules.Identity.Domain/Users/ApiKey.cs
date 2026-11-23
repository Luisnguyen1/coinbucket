using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.Users;

/// <summary>
/// A user-created API key for the public trading API (SEC-005). Requests are authenticated by an
/// HMAC-SHA256 signature computed with the key secret; the secret itself is stored encrypted
/// (AES-GCM via ASP.NET Data Protection) and is shown to the user exactly once at creation.
/// </summary>
public sealed class ApiKey : Entity<Guid>
{
    public const int KeyIdMaxLength = 64;
    public const int LabelMaxLength = 64;
    public const int MaxIpWhitelistEntries = 20;

    /// <summary>Scope tokens accepted from the API, mapped to claim names by the authentication handler.</summary>
    public static readonly string[] ValidScopes = ["read", "trade", "withdraw"];

    // Required by EF Core.
    private ApiKey() { }

    private ApiKey(
        Guid id,
        Guid userId,
        string keyId,
        string label,
        string secretCipher,
        bool canRead,
        bool canTrade,
        bool canWithdraw,
        string[] ipWhitelist,
        bool requires2Fa,
        DateTimeOffset createdAt
    )
        : base(id)
    {
        UserId = userId;
        KeyId = keyId;
        Label = label;
        SecretCipher = secretCipher;
        CanRead = canRead;
        CanTrade = canTrade;
        CanWithdraw = canWithdraw;
        IpWhitelist = ipWhitelist;
        Requires2Fa = requires2Fa;
        CreatedAt = createdAt;
    }

    public Guid UserId { get; private set; }

    /// <summary>Public key identifier sent in the X-API-KEY header. Not secret.</summary>
    public string KeyId { get; private set; } = string.Empty;

    public string Label { get; private set; } = string.Empty;

    /// <summary>The HMAC secret, encrypted at rest. Never returned after creation.</summary>
    public string SecretCipher { get; private set; } = string.Empty;

    public bool CanRead { get; private set; }

    public bool CanTrade { get; private set; }

    public bool CanWithdraw { get; private set; }

    /// <summary>CIDR-free IP allow-list. Empty means "any IP"; withdraw scope requires a non-empty list.</summary>
    public string[] IpWhitelist { get; private set; } = [];

    /// <summary>When true the key only authenticates while the account has 2FA enabled.</summary>
    public bool Requires2Fa { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? LastUsedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public static ApiKey Create(
        Guid userId,
        string keyId,
        string label,
        string secretCipher,
        IReadOnlyCollection<string> scopes,
        string[] ipWhitelist,
        bool requires2Fa,
        DateTimeOffset now
    )
    {
        var scopeSet = scopes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new ApiKey(
            Guid.CreateVersion7(),
            userId,
            keyId,
            label,
            secretCipher,
            scopeSet.Contains("read"),
            scopeSet.Contains("trade"),
            scopeSet.Contains("withdraw"),
            ipWhitelist,
            requires2Fa,
            now
        );
    }

    public void Revoke(DateTimeOffset now)
    {
        if (IsRevoked)
        {
            return;
        }

        RevokedAt = now;
    }

    public void MarkUsed(DateTimeOffset now) => LastUsedAt = now;

    /// <summary>The scopes granted to this key in API form ("read", "trade", "withdraw").</summary>
    public IReadOnlyList<string> Scopes =>
        [
            .. ValidScopes.Where(s =>
                (s == "read" && CanRead) || (s == "trade" && CanTrade) || (s == "withdraw" && CanWithdraw)
            ),
        ];

    /// <summary>True when the remote address is allowed by the whitelist (exact match, IPv4-mapped IPv6 normalized).</summary>
    public bool IsIpAllowed(string? remoteIp) => ApiKeyIpFilter.IsAllowed(IpWhitelist, remoteIp);
}

/// <summary>Exact-match IP whitelist evaluation shared by the domain and the authentication handler.</summary>
public static class ApiKeyIpFilter
{
    public static bool IsAllowed(IReadOnlyList<string> whitelist, string? remoteIp)
    {
        if (whitelist.Count == 0)
        {
            return true;
        }

        if (remoteIp is null || !IPAddress.TryParse(remoteIp, out var address))
        {
            return false;
        }

        return whitelist.Any(entry =>
            IPAddress.TryParse(entry, out var allowed) && Normalize(allowed).Equals(Normalize(address))
        );
    }

    /// <summary>Maps IPv4-mapped IPv6 addresses (e.g. "::ffff:127.0.0.1") to their IPv4 form for comparison.</summary>
    private static IPAddress Normalize(IPAddress address) =>
        address.AddressFamily == AddressFamily.InterNetworkV6
        && address.ToString().StartsWith("::ffff:", StringComparison.Ordinal)
            ? address.MapToIPv4()
            : address;
}

/// <summary>Serializes the IP whitelist column to JSON (EF value conversion lives in the DbContext).</summary>
public static class ApiKeyIpWhitelistConverter
{
    public static string ToJson(string[] entries) => JsonSerializer.Serialize(entries);

    public static string[] FromJson(string json) => JsonSerializer.Deserialize<string[]>(json) ?? [];
}
