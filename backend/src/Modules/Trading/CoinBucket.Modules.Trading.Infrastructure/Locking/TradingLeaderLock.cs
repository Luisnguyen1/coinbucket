using StackExchange.Redis;

namespace CoinBucket.Modules.Trading.Infrastructure.Locking;

/// <summary>
/// Minimal Redis lease for Trading's leader-gated workers (demo bot, fee tier recalc, settlement sweep),
/// mirroring the Ledger/Market pattern: SET NX PX to acquire, compare-token DEL to release, lease expiry as
/// crash safety. Uses the multiplexer registered by the API host when present.
/// </summary>
internal static class TradingLeaderLock
{
    private static readonly string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            return redis.call('DEL', KEYS[1])
        end
        return 0
        """;

    public static async Task<TradingLockHandle?> TryAcquireAsync(
        IDatabase database,
        string key,
        TimeSpan lease,
        CancellationToken cancellationToken
    )
    {
        var token = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        var acquired = await database.StringSetAsync(key, token, lease, When.NotExists);
        return acquired ? new TradingLockHandle(database, key, token) : null;
    }

    internal sealed class TradingLockHandle(IDatabase database, string key, string token) : IAsyncDisposable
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
