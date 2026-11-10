using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.Extensions.Configuration;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

internal sealed class RedisAuthThrottle(IConnectionMultiplexer redis, IConfiguration configuration) : IAuthThrottle
{
    public async Task<ThrottleDecision> HitAsync(string action, string subject, CancellationToken cancellationToken)
    {
        var normalized = subject.Trim().ToLowerInvariant();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(normalized))).ToLowerInvariant();
        var key = $"coinbucket:throttle:{action}:{hash}";

        var section = $"Identity:Throttle:{char.ToUpperInvariant(action[0])}{action[1..]}";
        var permitLimit = configuration.GetValue($"{section}:PermitLimit", 20);
        var windowMinutes = configuration.GetValue($"{section}:WindowMinutes", 15);

        var db = redis.GetDatabase();
        var count = await db.StringIncrementAsync(key);
        if (count == 1)
        {
            await db.KeyExpireAsync(key, TimeSpan.FromMinutes(windowMinutes));
        }

        return count <= permitLimit ? ThrottleDecision.Allowed : ThrottleDecision.Blocked;
    }
}
