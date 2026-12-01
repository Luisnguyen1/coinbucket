using CoinBucket.Modules.Identity.Domain.ApiKeys;

namespace CoinBucket.Modules.Identity.Application.Abstractions;

public sealed record ApiKeyLookupEntry(ApiKey ApiKey, byte[] SecretPlaintext);

public interface IApiKeyLookup
{
    Task<ApiKeyLookupEntry?> GetAsync(string keyId, CancellationToken cancellationToken);
    Task InvalidateAsync(string keyId, CancellationToken cancellationToken);
}
