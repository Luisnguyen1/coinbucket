using System.Security.Cryptography;
using System.Text;
using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>
/// Redis-backed two-factor sign-in challenges (SEC-001). The raw token never reaches Redis: only its
/// SHA-256 hex is used in the key. Each entry lives for five minutes and is destroyed after five wrong
/// codes or when it is successfully consumed, so it can never be replayed.
/// </summary>
internal sealed class RedisTwoFactorChallengeStore(IConnectionMultiplexer redis, TimeProvider timeProvider)
    : ITwoFactorChallengeStore
{
    private const string KeyPrefix = "coinbucket:2fa-challenge:";
    private const string UserIdField = "userId";
    private const string AttemptsField = "attempts";

    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);

    // Create the hash and its TTL in one step so a crash can never leave a challenge without expiry.
    private const string CreateScript = """
        redis.call('HSET', KEYS[1], 'userId', ARGV[1], 'attempts', 0)
        redis.call('PEXPIRE', KEYS[1], ARGV[2])
        return 1
        """;

    // Increment atomically: destroy the challenge on the fifth failure and return "userId|attempts".
    private const string IncrementScript = """
        local attempts = redis.call('HINCRBY', KEYS[1], 'attempts', 1)
        if attempts >= tonumber(ARGV[1]) then
          redis.call('DEL', KEYS[1])
          return nil
        end
        local userId = redis.call('HGET', KEYS[1], 'userId')
        if not userId then
          redis.call('DEL', KEYS[1])
          return nil
        end
        return userId .. '|' .. attempts
        """;

    public int MaxAttempts => 5;

    public async Task<TwoFactorChallengeValue> CreateAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var token = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(32));
        var db = redis.GetDatabase();

        await db.ScriptEvaluateAsync(
            CreateScript,
            [KeyFor(token)],
            [userId.ToString(), (long)Lifetime.TotalMilliseconds]
        );

        return new TwoFactorChallengeValue(token, timeProvider.GetUtcNow().Add(Lifetime));
    }

    public async Task<TwoFactorChallengeState?> GetAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var db = redis.GetDatabase();
        var entries = await db.HashGetAllAsync(KeyFor(token));

        return TryParse(entries, out var state) ? state : null;
    }

    public async Task<TwoFactorChallengeState?> IncrementAttemptsAsync(
        string token,
        CancellationToken cancellationToken = default
    )
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var db = redis.GetDatabase();
        var result = await db.ScriptEvaluateAsync(IncrementScript, [KeyFor(token)], [MaxAttempts]);

        if (result.IsNull)
        {
            return null;
        }

        var parts = ((string)result!).Split('|', 2);
        return parts.Length == 2 && Guid.TryParse(parts[0], out var userId) && int.TryParse(parts[1], out var attempts)
            ? new TwoFactorChallengeState(userId, attempts)
            : null;
    }

    public async Task ConsumeAsync(string token, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return;
        }

        await redis.GetDatabase().KeyDeleteAsync(KeyFor(token));
    }

    private static bool TryParse(HashEntry[] entries, out TwoFactorChallengeState state)
    {
        state = default!;
        if (entries.Length == 0)
        {
            return false;
        }

        Guid? userId = null;
        var attempts = 0;
        foreach (var entry in entries)
        {
            if (entry.Name == UserIdField && Guid.TryParse((string?)entry.Value, out var parsed))
            {
                userId = parsed;
            }
            else if (entry.Name == AttemptsField && int.TryParse((string?)entry.Value, out var parsedAttempts))
            {
                attempts = parsedAttempts;
            }
        }

        if (userId is null)
        {
            return false;
        }

        state = new TwoFactorChallengeState(userId.Value, attempts);
        return true;
    }

    private static string KeyFor(string token) =>
        KeyPrefix + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
