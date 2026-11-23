using CoinBucket.Modules.PublicApi.Application.RateLimiting;
using StackExchange.Redis;

namespace CoinBucket.Modules.PublicApi.Infrastructure.RateLimiting;

/// <summary>
/// Redis counters of the weighted limiter (API-003). Keys are namespaced under publicapi:rl and expire
/// with their window, so the set of live keys stays proportional to active callers. INCRBY + EXPIRE on
/// first hit is the standard fixed-window pattern; the small race (two first requests) only ever leaves a
/// key without TTL for one window length before it is overwritten by the next window index.
/// </summary>
internal sealed class RedisRateLimitCounter(IConnectionMultiplexer redis) : IRateLimitCounter
{
    private const string Prefix = "publicapi:rl";

    public async Task<long> AddWeightAsync(
        string scope,
        string identity,
        long window,
        int weight,
        CancellationToken cancellationToken = default
    )
    {
        var db = redis.GetDatabase();
        var key = $"{Prefix}:{scope}:{identity}:w{window.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
        var total = await db.StringIncrementAsync(key, weight);
        if (total == weight)
        {
            await db.KeyExpireAsync(key, TimeSpan.FromSeconds(RateLimitPolicy.WindowSeconds + 1));
        }

        return total;
    }

    public async Task<long> AddOffenseAsync(
        string scope,
        string identity,
        CancellationToken cancellationToken = default
    )
    {
        var db = redis.GetDatabase();
        var key = $"{Prefix}:{scope}:{identity}:off";
        var count = await db.StringIncrementAsync(key);
        if (count == 1)
        {
            await db.KeyExpireAsync(key, TimeSpan.FromSeconds(RateLimitPolicy.OffenseWindowSeconds));
        }

        return count;
    }

    public async Task<long> GetBlockTtlAsync(
        string scope,
        string identity,
        CancellationToken cancellationToken = default
    )
    {
        var ttl = await redis.GetDatabase().KeyTimeToLiveAsync($"{Prefix}:{scope}:{identity}:blk");
        return ttl is null ? 0 : (long)ttl.Value.TotalSeconds;
    }

    public Task BlockAsync(string scope, string identity, int seconds, CancellationToken cancellationToken = default) =>
        redis
            .GetDatabase()
            .StringSetAsync(
                $"{Prefix}:{scope}:{identity}:blk",
                "1",
                TimeSpan.FromSeconds(seconds),
                When.Always,
                CommandFlags.FireAndForget
            );
}
