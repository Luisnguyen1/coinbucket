using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CoinBucket.Modules.Market.Infrastructure.Locking;

/// <summary>
/// A held Redis lock: renews the lease via a background timer (compare-token PEXPIRE in Lua so only the
/// owner extends it) and releases it (compare-token DEL) on dispose. If renewal fails (Redis down or lease
/// lost), <see cref="IsHeld"/> turns false and the holder must stop acting as leader.
/// </summary>
internal sealed partial class RedisLockHandle : IAsyncDisposable
{
    private static readonly string RenewScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            return redis.call('PEXPIRE', KEYS[1], ARGV[2])
        end
        return 0
        """;

    private static readonly string ReleaseScript = """
        if redis.call('GET', KEYS[1]) == ARGV[1] then
            return redis.call('DEL', KEYS[1])
        end
        return 0
        """;

    private readonly IDatabase _database;
    private readonly string _key;
    private readonly string _token;
    private readonly TimeSpan _lease;
    private readonly TimeSpan _renewInterval;
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _renewalTask;
    private int _held;

    private RedisLockHandle(
        IDatabase database,
        string key,
        string token,
        TimeSpan lease,
        TimeSpan renewInterval,
        ILogger logger
    )
    {
        _database = database;
        _key = key;
        _token = token;
        _lease = lease;
        _renewInterval = renewInterval;
        _logger = logger;
        _held = 1;
        _renewalTask = Task.Run(() => RenewLoopAsync(_cts.Token));
    }

    public bool IsHeld => Volatile.Read(ref _held) == 1;

    /// <summary>Tries to acquire <paramref name="key"/> with SET NX PX, holding it for <paramref name="lease"/>.</summary>
    public static async Task<RedisLockHandle?> TryAcquireAsync(
        IDatabase database,
        string key,
        TimeSpan lease,
        TimeSpan renewInterval,
        ILogger logger,
        CancellationToken cancellationToken
    )
    {
        var token = $"{Environment.MachineName}:{Guid.NewGuid():N}";
        var acquired = await database.StringSetAsync(key, token, lease, When.NotExists);
        return acquired ? new RedisLockHandle(database, key, token, lease, renewInterval, logger) : null;
    }

    private async Task RenewLoopAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(_renewInterval);
        try
        {
            while (
                IsHeld
                && !cancellationToken.IsCancellationRequested
                && await timer.WaitForNextTickAsync(cancellationToken)
            )
            {
                var result = (int)
                    await _database.ScriptEvaluateAsync(
                        RenewScript,
                        [(RedisKey)_key],
                        [_token, (long)_lease.TotalMilliseconds]
                    );
                if (result != 1)
                {
                    // Lease lost (expiry, Redis flush, network partition): stop acting as leader immediately.
                    Volatile.Write(ref _held, 0);
                    LogLeaseLost(_logger, _key);
                    return;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Disposed: normal shutdown.
        }
        catch (Exception ex)
        {
            Volatile.Write(ref _held, 0);
            LogRenewalFailed(_logger, ex, _key);
        }
    }

    public async ValueTask DisposeAsync()
    {
        Volatile.Write(ref _held, 0);
        _cts.Cancel();
        try
        {
            await _renewalTask;
        }
        catch (OperationCanceledException)
        {
            // Expected during shutdown.
        }

        try
        {
            await _database.ScriptEvaluateAsync(ReleaseScript, [(RedisKey)_key], [_token]);
        }
        catch (Exception ex)
        {
            // Best effort: the lease expires on its own if release fails.
            LogReleaseFailed(_logger, ex, _key);
        }

        _cts.Dispose();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Lost the lease on Redis lock {LockKey}")]
    private static partial void LogLeaseLost(ILogger logger, string lockKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to renew Redis lock {LockKey}; giving up leadership")]
    private static partial void LogRenewalFailed(ILogger logger, Exception exception, string lockKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Failed to release Redis lock {LockKey}; lease will expire")]
    private static partial void LogReleaseFailed(ILogger logger, Exception exception, string lockKey);
}

/// <summary>
/// Redis distributed lock (SET NX PX + lease renewal) ensuring only one API replica runs the market sync,
/// backfill and FX workers (MKT-005). Failover happens within one sync interval: the lease is renewed while
/// the leader lives and expires otherwise, so another replica acquires it on its next tick.
/// Uses the multiplexer the app already registers for the HybridCache L2 / SignalR backplane.
/// </summary>
internal sealed class RedisDistributedLock(IConnectionMultiplexer redis, ILogger<RedisDistributedLock> logger)
{
    public async Task<RedisLockHandle?> TryAcquireAsync(string key, TimeSpan lease, TimeSpan renewInterval) =>
        await RedisLockHandle.TryAcquireAsync(
            redis.GetDatabase(),
            key,
            lease,
            renewInterval,
            logger,
            CancellationToken.None
        );
}
