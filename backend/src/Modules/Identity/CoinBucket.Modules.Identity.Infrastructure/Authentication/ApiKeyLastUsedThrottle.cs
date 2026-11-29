using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Authentication;

internal interface IApiKeyLastUsedThrottle
{
    Task<bool> TryMarkAsync(Guid keyId, CancellationToken cancellationToken);
}

internal sealed class RedisApiKeyLastUsedThrottle(IConnectionMultiplexer redis) : IApiKeyLastUsedThrottle
{
    public async Task<bool> TryMarkAsync(Guid keyId, CancellationToken cancellationToken)
    {
        _ = cancellationToken;
        var db = redis.GetDatabase();
        return await db.StringSetAsync(
            $"coinbucket:apikey-used:{keyId:N}",
            "1",
            TimeSpan.FromMinutes(1),
            When.NotExists
        );
    }
}
