using StackExchange.Redis;

namespace CoinBucket.Modules.Kyc.Infrastructure.Locking;

/// <summary>
/// Minimal Redis lease for the KYC recheck worker (KYC-005): SET NX PX to acquire, compare-token DEL
/// to release, lease expiry as crash safety. Re-implemented here (instead of referencing Market's lock)
/// because modules may not share internals; scans are short, so lease renewal is unnecessary.
/// Uses the multiplexer the API registers (ApiDefaults) or falls back to the shared Redis connection string.
/// </summary>
internal static class KycLeaderLock
{
    private static readonly string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            return redis.call('DEL', KEYS[1])
        end
        return 0
        """;

    public static async Task<KycLockHandle?> TryAcquireAsync(
        IDatabase database,
        string key,
        TimeSpan lease,
        CancellationToken cancellationToken
    )
    {
        var token = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        var acquired = await database.StringSetAsync(key, token, lease, When.NotExists);
        return acquired ? new KycLockHandle(database, key, token) : null;
    }

    internal sealed class KycLockHandle(IDatabase database, string key, string token) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            try
            {
                await database.ScriptEvaluateAsync(ReleaseScript, [(RedisKey)key], [token]);
            }
            catch
            {
                // Best effort: the lease expires on its own if release fails.
            }
        }
    }
}
