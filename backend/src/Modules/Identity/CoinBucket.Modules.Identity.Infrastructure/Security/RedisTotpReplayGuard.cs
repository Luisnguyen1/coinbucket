using CoinBucket.Modules.Identity.Application.Abstractions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Redis-backed TOTP replay guard (SEC-001): SET NX coinbucket:totp-used:{userId}:{code} EX 90.
/// </summary>
internal sealed class RedisTotpReplayGuard(IConnectionMultiplexer redis) : ITotpReplayGuard
{
    public async Task<bool> TryConsumeAsync(Guid userId, string code, CancellationToken cancellationToken = default)
    {
        var db = redis.GetDatabase();
        var key = $"coinbucket:totp-used:{userId}:{code.Trim()}";
        return await db.StringSetAsync(key, "1", TimeSpan.FromSeconds(90), When.NotExists);
    }
}
