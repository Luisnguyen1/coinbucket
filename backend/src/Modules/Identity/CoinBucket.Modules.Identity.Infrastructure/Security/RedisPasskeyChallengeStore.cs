using System.Text.Json;
using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CoinBucket.Modules.Identity.Infrastructure.Security;

/// <summary>One pending WebAuthn ceremony: the serialized options plus flow-specific metadata.</summary>
internal sealed record StoredPasskeyChallenge(string OptionsJson, Guid UserId, string? Label);

internal static class PasskeyChallengeKeys
{
    private const string Prefix = "cb:identity:passkey-challenge";

    public static string For(string purpose, string challengeKey) => $"{Prefix}:{purpose}:{challengeKey}";
}

/// <summary>
/// Server-side WebAuthn challenge storage (SEC-007). Challenges live in Redis for a few minutes keyed by
/// the challenge itself (the browser echoes it inside clientDataJSON) and are consumed exactly once via
/// an atomic GET+DEL, so a challenge can never be replayed.
/// </summary>
internal interface IPasskeyChallengeStore
{
    Task SaveAsync(
        string purpose,
        string challengeKey,
        StoredPasskeyChallenge challenge,
        TimeSpan timeToLive,
        CancellationToken cancellationToken
    );

    /// <summary>Atomically removes and returns the stored challenge, or null when absent/expired.</summary>
    Task<StoredPasskeyChallenge?> ConsumeAsync(
        string purpose,
        string challengeKey,
        CancellationToken cancellationToken
    );
}

internal sealed partial class RedisPasskeyChallengeStore(
    IConnectionMultiplexer redis,
    ILogger<RedisPasskeyChallengeStore> logger
) : IPasskeyChallengeStore
{
    // GET + DEL in one script so concurrent verifications can never both win.
    private const string ConsumeScript = """
        local value = redis.call('GET', KEYS[1])
        if value then redis.call('DEL', KEYS[1]) end
        return value
        """;

    public async Task SaveAsync(
        string purpose,
        string challengeKey,
        StoredPasskeyChallenge challenge,
        TimeSpan timeToLive,
        CancellationToken cancellationToken
    )
    {
        var db = redis.GetDatabase();
        await db.StringSetAsync(
            (RedisKey)PasskeyChallengeKeys.For(purpose, challengeKey),
            (RedisValue)JsonSerializer.Serialize(challenge),
            timeToLive
        );
    }

    public async Task<StoredPasskeyChallenge?> ConsumeAsync(
        string purpose,
        string challengeKey,
        CancellationToken cancellationToken
    )
    {
        var db = redis.GetDatabase();
        var result = await db.ScriptEvaluateAsync(
            ConsumeScript,
            [(RedisKey)PasskeyChallengeKeys.For(purpose, challengeKey)]
        );

        if (result.IsNull)
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<StoredPasskeyChallenge>((string)result!);
        }
        catch (JsonException)
        {
            LogCorruptChallenge(challengeKey);
            return null;
        }
    }

    [LoggerMessage(
        EventId = 2101,
        Level = LogLevel.Error,
        Message = "Stored passkey challenge payload could not be parsed (ChallengeKey = {ChallengeKey})"
    )]
    private partial void LogCorruptChallenge(string challengeKey);
}
