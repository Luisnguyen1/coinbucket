namespace CoinBucket.Modules.PublicApi.Application.RateLimiting;

/// <summary>What the limiter decided for one request (API-003).</summary>
public enum RateLimitVerdict
{
    /// <summary>Inside the budget; serve the request.</summary>
    Allowed,

    /// <summary>Weight budget exceeded: respond 429 + Retry-After.</summary>
    TooManyRequests,

    /// <summary>Repeat offender is temporarily blocked: respond 418 + Retry-After.</summary>
    Blocked,
}

/// <summary>The decision plus the usage number reported in X-MBX-USED-WEIGHT-1M.</summary>
public sealed record RateLimitDecision(RateLimitVerdict Verdict, long UsedWeight, int RetryAfterSeconds);

/// <summary>
/// Pure decision math of the Redis-backed weighted limiter (API-003): fixed 60-second windows keyed by
/// (scope, identity, window index), and a simple escalation counter that turns repeat offenders into a
/// two-minute 418 block. All Redis I/O lives behind <see cref="IRateLimitCounter"/>; this class is the
/// unit-tested part.
/// </summary>
public static class RateLimitPolicy
{
    /// <summary>Window length in seconds (X-MBX-USED-WEIGHT-1M is the per-minute figure).</summary>
    public const int WindowSeconds = 60;

    /// <summary>How long a 418 block lasts.</summary>
    public const int BlockSeconds = 120;

    /// <summary>429s inside the offense window before the caller is blocked.</summary>
    public const int BlockOffenseThreshold = 3;

    /// <summary>How long 429 offenses are remembered (fresh starts once it lapses).</summary>
    public const int OffenseWindowSeconds = 600;

    /// <summary>Index of the fixed window containing <paramref name="nowMs"/>.</summary>
    public static long WindowOf(long nowMs) => nowMs / 1000 / WindowSeconds;

    /// <summary>Seconds until the current window rolls over (the 429 Retry-After value).</summary>
    public static int SecondsToNextWindow(long nowMs) => (int)(WindowSeconds - (nowMs / 1000 % WindowSeconds));

    /// <summary>Whether the used weight is still inside the budget.</summary>
    public static RateLimitDecision Evaluate(long usedWeight, long limitPerWindow, long nowMs) =>
        usedWeight > limitPerWindow
            ? new RateLimitDecision(RateLimitVerdict.TooManyRequests, usedWeight, SecondsToNextWindow(nowMs))
            : new RateLimitDecision(RateLimitVerdict.Allowed, usedWeight, 0);

    /// <summary>Whether the caller just crossed the offense threshold and must be blocked for <see cref="BlockSeconds"/>.</summary>
    public static bool ShouldBlock(long offenseCount) => offenseCount >= BlockOffenseThreshold;

    /// <summary>Seconds the caller still has to wait on a 418 block (0 = not blocked).</summary>
    public static int RemainingBlockSeconds(long blockTtlSeconds) => (int)Math.Clamp(blockTtlSeconds, 0, BlockSeconds);
}

/// <summary>Redis counter operations the middleware needs (implemented over IConnectionMultiplexer).</summary>
public interface IRateLimitCounter
{
    /// <summary>Adds <paramref name="weight"/> to the caller's current window and returns the new total.</summary>
    Task<long> AddWeightAsync(
        string scope,
        string identity,
        long window,
        int weight,
        CancellationToken cancellationToken = default
    );

    /// <summary>Counts one 429 offense and returns the number of offenses in the offense window.</summary>
    Task<long> AddOffenseAsync(string scope, string identity, CancellationToken cancellationToken = default);

    /// <summary>TTL of an active block in seconds, or 0/-1 when not blocked.</summary>
    Task<long> GetBlockTtlAsync(string scope, string identity, CancellationToken cancellationToken = default);

    /// <summary>Blocks the caller (repeat offender).</summary>
    Task BlockAsync(string scope, string identity, int seconds, CancellationToken cancellationToken = default);
}
