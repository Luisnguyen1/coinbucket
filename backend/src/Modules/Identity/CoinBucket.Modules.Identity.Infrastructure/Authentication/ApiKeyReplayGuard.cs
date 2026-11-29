using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal interface IApiKeyReplayGuard
{
    Task<bool> TryReserveAsync(string keyId, string signature, int recvWindowMilliseconds, CancellationToken cancellationToken);
}

internal sealed class RedisApiKeyReplayGuard(IConnectionMultiplexer redis) : IApiKeyReplayGuard
{
    public async Task<bool> TryReserveAsync(
        string keyId,
        string signature,
        int recvWindowMilliseconds,
        CancellationToken cancellationToken
    )
    {
        _ = cancellationToken;
        var ttlSeconds = Math.Max(1, (int)Math.Ceiling(recvWindowMilliseconds / 1000d) + 1);
        var db = redis.GetDatabase();
        return await db.StringSetAsync(
            $"coinbucket:apikey-sig:{keyId}:{signature}",
            "1",
            TimeSpan.FromSeconds(ttlSeconds),
            When.NotExists
        );
    }
}
