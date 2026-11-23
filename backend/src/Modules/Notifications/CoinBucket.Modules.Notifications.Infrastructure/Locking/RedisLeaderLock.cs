using Microsoft.Extensions.Logging;
using StackExchange.Redis;

namespace CoinBucket.Modules.Notifications.Infrastructure.Locking;

/// <summary>
/// A held Redis lock: renews the lease via a background timer (compare-token PEXPIRE in Lua so only the
/// owner extends it) and releases it (compare-token DEL) on dispose. If renewal fails (Redis down or lease
/// lost), <see cref="IsHeld"/> turns false and the holder must stop acting as leader.
/// </summary>
internal sealed partial class RedisLeaderLockHandle : IAsyncDisposable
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
    private readonly ILogger _logger;
    private readonly CancellationTokenSource _cts = new();
    private readonly Task _renewalTask;
    private int _held;

    private RedisLeaderLockHandle(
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
        _logger = logger;
        _held = 1;
        _renewalTask = Task.Run(() => RenewLoopAsync(renewInterval, _cts.Token));
    }

    public bool IsHeld => Volatile.Read(ref _held) == 1;

    /// <summary>Tries to acquire <paramref name="key"/> with SET NX PX, holding it for <paramref name="lease"/>.</summary>
    public static async Task<RedisLeaderLockHandle?> TryAcquireAsync(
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
        return acquired ? new RedisLeaderLockHandle(database, key, token, lease, renewInterval, logger) : null;
    }

    private async Task RenewLoopAsync(TimeSpan renewInterval, CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(renewInterval);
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
/// Redis distributed lock (SET NX PX + lease renewal) electing the single replica that runs the email outbox
/// worker (NTF-001). Local re-implementation on purpose: modules never reference each other's internals, and
/// only this module needs the lock today. Uses the shared IConnectionMultiplexer registered by the API host.
/// </summary>
internal sealed class RedisLeaderLock(IConnectionMultiplexer redis, ILogger<RedisLeaderLock> logger)
{
    public async Task<RedisLeaderLockHandle?> TryAcquireAsync(string key, TimeSpan lease, TimeSpan renewInterval) =>
        await RedisLeaderLockHandle.TryAcquireAsync(
            redis.GetDatabase(),
            key,
            lease,
            renewInterval,
            logger,
            CancellationToken.None
        );
}
