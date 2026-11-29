using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.ApiKeys;
using Microsoft.Extensions.Caching.Hybrid;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

internal sealed class ApiKeyLookup(IApiKeyRepository repository, IApiKeySecretProtector protector, HybridCache cache)
    : IApiKeyLookup
{
    public async Task<ApiKeyLookupEntry?> GetAsync(string keyId, CancellationToken cancellationToken)
    {
        var cached = await cache.GetOrCreateAsync(
            $"api-key:{keyId}",
            async ct =>
            {
                var key = await repository.GetByKeyIdAsync(keyId, ct);
                if (key is null)
                {
                    return null;
                }

                var secret = protector.Unprotect(key.SecretCiphertext);
                if (secret is null)
                {
                    return null;
                }

                return new ApiKeyLookupCache(
                    key.Id,
                    key.UserId,
                    key.Label,
                    key.KeyId,
                    key.SecretCiphertext,
                    (int)key.Scopes,
                    key.IpWhitelist,
                    key.CreatedAt,
                    key.ExpiresAt,
                    key.LastUsedAt,
                    key.LastUsedIp,
                    key.RevokedAt,
                    System.Text.Encoding.UTF8.GetBytes(secret)
                );
            },
            new HybridCacheEntryOptions { Expiration = TimeSpan.FromMinutes(1) },
            [$"api-key:{keyId}"],
            cancellationToken
        );

        return cached is null ? null : new ApiKeyLookupEntry(cached.ToEntity(), cached.SecretPlaintext);
    }

    public Task InvalidateAsync(string keyId, CancellationToken cancellationToken) =>
        cache.RemoveByTagAsync($"api-key:{keyId}", cancellationToken).AsTask();

    private sealed record ApiKeyLookupCache(
        Guid Id,
        Guid UserId,
        string Label,
        string KeyId,
        byte[] SecretCiphertext,
        int Scopes,
        string[] IpWhitelist,
        DateTimeOffset CreatedAt,
        DateTimeOffset? ExpiresAt,
        DateTimeOffset? LastUsedAt,
        string? LastUsedIp,
        DateTimeOffset? RevokedAt,
        byte[] SecretPlaintext
    )
    {
        public ApiKey ToEntity()
        {
            var key = ApiKey.Create(UserId, Label, KeyId, SecretCiphertext, (ApiKeyScopes)Scopes, IpWhitelist, CreatedAt);
            typeof(ApiKey).GetProperty(nameof(ApiKey.Id))!.SetValue(key, Id);
            typeof(ApiKey).GetProperty(nameof(ApiKey.ExpiresAt))!.SetValue(key, ExpiresAt);
            typeof(ApiKey).GetProperty(nameof(ApiKey.LastUsedAt))!.SetValue(key, LastUsedAt);
            typeof(ApiKey).GetProperty(nameof(ApiKey.LastUsedIp))!.SetValue(key, LastUsedIp);
            typeof(ApiKey).GetProperty(nameof(ApiKey.RevokedAt))!.SetValue(key, RevokedAt);
            typeof(ApiKey).GetProperty(nameof(ApiKey.Scopes))!.SetValue(key, (ApiKeyScopes)Scopes);
            return key;
        }
    }
}
