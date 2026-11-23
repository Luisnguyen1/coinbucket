using StackExchange.Redis;

namespace CoinBucket.Modules.Wallet.Infrastructure.Workers;

/// <summary>
/// Minimal Redis lease for the Wallet workers, mirroring the Ledger/Kyc locks: SET NX PX to acquire,
/// compare-token DEL to release, lease expiry as crash safety. Uses the multiplexer the API registers
/// or falls back to the shared Redis connection string.
/// </summary>
internal static class WalletLeaderLock
{
    private static readonly string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            return redis.call('DEL', KEYS[1])
        end
        return 0
        """;

    public static async Task<WalletLockHandle?> TryAcquireAsync(
        IDatabase database,
        string key,
        TimeSpan lease,
        CancellationToken cancellationToken
    )
    {
        var token = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        var acquired = await database.StringSetAsync(key, token, lease, When.NotExists);
        return acquired ? new WalletLockHandle(database, key, token) : null;
    }

    internal sealed class WalletLockHandle(IDatabase database, string key, string token) : IAsyncDisposable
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
