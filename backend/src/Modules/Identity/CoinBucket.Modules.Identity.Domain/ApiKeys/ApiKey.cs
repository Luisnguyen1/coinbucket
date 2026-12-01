using System.Net;
using CoinBucket.BuildingBlocks.Domain;

namespace CoinBucket.Modules.Identity.Domain.ApiKeys;

public sealed class ApiKey : Entity<Guid>
{
    public const int LabelMaxLength = 50;
    public const int KeyIdLength = 36; // cbk_ + 32
    public const int MaxIpWhitelistEntries = 20;
    public const int MaxActiveKeysPerUser = 20;
    public static readonly TimeSpan NoWhitelistExpiry = TimeSpan.FromDays(90);

    private ApiKey() { }

    private ApiKey(
        Guid id,
        Guid userId,
        string label,
        string keyId,
        byte[] secretCiphertext,
        ApiKeyScopes scopes,
        string[] ipWhitelist,
        DateTimeOffset createdAt,
        DateTimeOffset? expiresAt
    )
        : base(id)
    {
        UserId = userId;
        Label = label;
        KeyId = keyId;
        SecretCiphertext = secretCiphertext;
        Scopes = scopes;
        IpWhitelist = ipWhitelist;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid UserId { get; private set; }
    public string Label { get; private set; } = string.Empty;
    public string KeyId { get; private set; } = string.Empty;
    public byte[] SecretCiphertext { get; private set; } = [];
    public ApiKeyScopes Scopes { get; private set; }
    public string[] IpWhitelist { get; private set; } = [];
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset? ExpiresAt { get; private set; }
    public DateTimeOffset? LastUsedAt { get; private set; }
    public string? LastUsedIp { get; private set; }
    public DateTimeOffset? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;
    public bool IsExpired(DateTimeOffset now) => ExpiresAt.HasValue && ExpiresAt.Value <= now;
    public bool IsActive(DateTimeOffset now) => !IsRevoked && !IsExpired(now);

    public static ApiKey Create(
        Guid userId,
        string label,
        string keyId,
        byte[] secretCiphertext,
        ApiKeyScopes scopes,
        string[] ipWhitelist,
        DateTimeOffset now
    )
    {
        scopes |= ApiKeyScopes.Read;
        var expiresAt = ipWhitelist.Length == 0 ? now.Add(NoWhitelistExpiry) : (DateTimeOffset?)null;
        return new ApiKey(
            Guid.CreateVersion7(),
            userId,
            label.Trim(),
            keyId,
            secretCiphertext,
            scopes,
            ipWhitelist,
            now,
            expiresAt
        );
    }

    public void Update(string? label, ApiKeyScopes? scopes, string[]? ipWhitelist, DateTimeOffset now)
    {
        if (!string.IsNullOrWhiteSpace(label))
        {
            Label = label.Trim();
        }

        if (scopes.HasValue)
        {
            Scopes = scopes.Value | ApiKeyScopes.Read;
        }

        if (ipWhitelist is not null)
        {
            IpWhitelist = ipWhitelist;
            ExpiresAt = ipWhitelist.Length == 0 ? (ExpiresAt ?? now.Add(NoWhitelistExpiry)) : null;
        }
    }

    public void Revoke(DateTimeOffset now)
    {
        if (RevokedAt is null)
        {
            RevokedAt = now;
        }
    }

    public void MarkUsed(DateTimeOffset now, string? ip)
    {
        LastUsedAt = now;
        if (!string.IsNullOrWhiteSpace(ip))
        {
            LastUsedIp = ip;
        }
    }

    public bool IsIpAllowed(string? remoteIp) => ApiKeyIpWhitelist.IsAllowed(IpWhitelist, remoteIp);
}

public static class ApiKeyIpWhitelist
{
    public static bool IsAllowed(IReadOnlyList<string> whitelist, string? remoteIp)
    {
        if (whitelist.Count == 0)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(remoteIp) || !IPAddress.TryParse(remoteIp, out var remote))
        {
            return false;
        }

        remote = Normalize(remote);
        foreach (var entry in whitelist)
        {
            if (IPNetwork.TryParse(entry, out var network))
            {
                if (network.Contains(remote))
                {
                    return true;
                }

                continue;
            }

            if (IPAddress.TryParse(entry, out var ip) && Normalize(ip).Equals(remote))
            {
                return true;
            }
        }

        return false;
    }

    public static bool TryNormalize(IReadOnlyList<string>? entries, out string[] normalized)
    {
        normalized = [];
        entries ??= [];
        if (entries.Count > ApiKey.MaxIpWhitelistEntries)
        {
            return false;
        }

        var list = new List<string>(entries.Count);
        foreach (var raw in entries)
        {
            var trimmed = raw.Trim();
            if (trimmed.Length == 0)
            {
                continue;
            }

            if (IPNetwork.TryParse(trimmed, out var network))
            {
                list.Add(network.ToString());
                continue;
            }

            if (IPAddress.TryParse(trimmed, out var ip))
            {
                list.Add(Normalize(ip).ToString());
                continue;
            }

            return false;
        }

        normalized = [.. list.Distinct(StringComparer.OrdinalIgnoreCase)];
        return true;
    }

    private static IPAddress Normalize(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
}
