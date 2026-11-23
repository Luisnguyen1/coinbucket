using CoinBucket.Modules.PublicApi.Application.ListenKeys;
using StackExchange.Redis;

namespace CoinBucket.Modules.PublicApi.Infrastructure.ListenKeys;

/// <summary>
/// Redis-backed listen-key store (API-002): key = SHA-256 of the listen key (never the raw key), value =
/// the bound user id, TTL = the sliding validity. Keepalive simply refreshes the TTL.
/// </summary>
internal sealed class RedisListenKeyStore(IConnectionMultiplexer redis) : IListenKeyStore
{
    private const string Prefix = "publicapi:listenkey";

    public async Task SaveAsync(
        string keyHash,
        Guid userId,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default
    )
    {
        await redis.GetDatabase().StringSetAsync($"{Prefix}:{keyHash}", userId.ToString(), timeToLive);
    }

    public async Task<bool> ExtendAsync(
        string keyHash,
        TimeSpan timeToLive,
        CancellationToken cancellationToken = default
    )
    {
        // Refresh the TTL only when the key still exists: expired keys must NOT be resurrected by a keepalive.
        return await redis.GetDatabase().KeyExpireAsync($"{Prefix}:{keyHash}", timeToLive);
    }

    public Task<bool> RemoveAsync(string keyHash, CancellationToken cancellationToken = default) =>
        redis.GetDatabase().KeyDeleteAsync($"{Prefix}:{keyHash}");
}
