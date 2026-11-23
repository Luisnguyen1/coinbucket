using CoinBucket.Modules.Notifications.Application.Emails;
using CoinBucket.Modules.Notifications.Infrastructure.Locking;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Notifications.Infrastructure.Workers;

/// <summary>
/// Drains the email outbox (NTF-001): polls for due rows and hands batches to the
/// <see cref="EmailOutboxProcessor"/> (template rendering at send time, SMTP delivery, exponential-backoff
/// retries, Failed rows with the last error for visibility). A Redis lock elects one leader across replicas;
/// non-leaders idle and take over within one poll interval when the leader dies.
/// </summary>
internal sealed partial class EmailOutboxWorker(
    IServiceScopeFactory scopeFactory,
    RedisLeaderLock leaderLock,
    IOptions<NotificationsOptions> options,
    ILogger<EmailOutboxWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var outbox = options.Value.Outbox;
        if (!outbox.Enabled)
        {
            LogDisabled();
            return;
        }

        var lease = TimeSpan.FromSeconds(outbox.Leadership.LeaseSeconds);
        var renew = TimeSpan.FromSeconds(outbox.Leadership.RenewSeconds);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(1, outbox.PollSeconds)));

        RedisLeaderLockHandle? handle = null;

        do
        {
            handle = await RunTickAsync(handle, outbox, lease, renew, stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));

        if (handle is not null)
        {
            await handle.DisposeAsync();
        }
    }

    private async Task<RedisLeaderLockHandle?> RunTickAsync(
        RedisLeaderLockHandle? handle,
        EmailOutboxOptions outbox,
        TimeSpan lease,
        TimeSpan renew,
        CancellationToken stoppingToken
    )
    {
        if (handle is not null && !handle.IsHeld)
        {
            // Lease lost mid-flight (Redis unreachable, expiry): drop it and contend again on this tick.
            await handle.DisposeAsync();
            handle = null;
        }

        if (handle is null)
        {
            handle = await leaderLock.TryAcquireAsync(outbox.Leadership.LockKey, lease, renew);
            if (handle is null)
            {
                return null;
            }

            LogBecameLeader();
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var processor = scope.ServiceProvider.GetRequiredService<EmailOutboxProcessor>();
            var delivered = await processor.ProcessDueBatchAsync(
                outbox.BatchSize,
                outbox.MaxAttempts,
                TimeSpan.FromSeconds(outbox.BaseBackoffSeconds),
                TimeSpan.FromSeconds(outbox.VisibilitySeconds),
                stoppingToken
            );

            if (delivered > 0)
            {
                LogBatchDelivered(delivered);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogProcessingFailed(ex);
        }

        return handle;
    }

    [LoggerMessage(
        EventId = 2510,
        Level = LogLevel.Information,
        Message = "Email outbox worker disabled by configuration"
    )]
    private partial void LogDisabled();

    [LoggerMessage(EventId = 2511, Level = LogLevel.Information, Message = "Acquired the email outbox leader lock")]
    private partial void LogBecameLeader();

    [LoggerMessage(EventId = 2512, Level = LogLevel.Information, Message = "Delivered {Count} outbox email(s)")]
    private partial void LogBatchDelivered(int count);

    [LoggerMessage(EventId = 2513, Level = LogLevel.Error, Message = "Email outbox processing pass failed")]
    private partial void LogProcessingFailed(Exception exception);
}
