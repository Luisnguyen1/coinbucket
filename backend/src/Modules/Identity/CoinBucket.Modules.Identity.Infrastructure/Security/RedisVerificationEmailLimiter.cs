using System.Globalization;
using CoinBucket.Modules.Identity.Application.Abstractions;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

internal sealed class RedisVerificationEmailLimiter(IConnectionMultiplexer redis) : IVerificationEmailLimiter
{
    private const int DailyLimit = 5;
    private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

    public async Task<bool> TryAcquireAsync(Guid userId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var db = redis.GetDatabase();
        var day = now.UtcDateTime.ToString("yyyyMMdd", CultureInfo.InvariantCulture);
        var dailyKey = $"coinbucket:verify-resend:{userId}:daily:{day}";
        var cooldownKey = $"coinbucket:verify-resend:{userId}:cooldown";

        if (await db.KeyExistsAsync(cooldownKey))
        {
            return false;
        }

        var dailyCount = await db.StringIncrementAsync(dailyKey);
        if (dailyCount == 1)
        {
            var endOfDay = new DateTimeOffset(now.UtcDateTime.Date.AddDays(1), TimeSpan.Zero);
            await db.KeyExpireAsync(dailyKey, endOfDay - now);
        }

        if (dailyCount > DailyLimit)
        {
            return false;
        }

        var acquired = await db.StringSetAsync(cooldownKey, "1", Cooldown, When.NotExists);
        return acquired;
    }
}
