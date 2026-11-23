using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using CoinBucket.Modules.Kyc.Infrastructure.Locking;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Kyc.Infrastructure.Workers;

/// <summary>
/// Background re-verification worker (KYC-005): Approved profiles whose <c>RecheckDueAt</c> has passed
/// are marked Expired — dropping their effective tier to 0 until they re-submit — with an audited
/// transition and a <see cref="KycStatusChangedIntegrationEvent"/> for Notifications. Leader-gated with
/// a short Redis lease so only one replica scans (per-instance scans would be harmless but wasteful).
/// </summary>
internal sealed partial class KycReverificationWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IOptions<KycOptions> options,
    ILogger<KycReverificationWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (settings.Recheck.ScanIntervalSeconds == 0)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.Recheck.ScanIntervalSeconds));

        do
        {
            try
            {
                var handle = await KycLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    settings.Leadership.LockKey,
                    TimeSpan.FromSeconds(settings.Leadership.LeaseSeconds),
                    stoppingToken
                );

                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    await ExpireDueProfilesAsync(settings, stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogScanFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ExpireDueProfilesAsync(KycOptions settings, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<IKycDbContext>();
        var auditLog = services.GetRequiredService<IAuditLog>();
        var eventBus = services.GetRequiredService<IEventBus>();

        var now = TimeProvider.System.GetUtcNow();
        var due = await db
            .KycProfiles.Where(p => p.Status == KycStatus.Approved && p.RecheckDueAt != null && p.RecheckDueAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var profile in due)
        {
            var before = profile.Status.ToWireForm();
            profile.MarkExpired(now);
            await db.SaveChangesAsync(cancellationToken);

            await auditLog.AppendAsync(
                new AuditEntryInput(
                    "Kyc.StatusChanged",
                    AuditActorType.System,
                    ActorUserId: null,
                    "KycProfile",
                    profile.UserId,
                    null,
                    null,
                    $"{{\"status\":\"{before}\",\"tier\":{(int)profile.Tier}}}",
                    $"{{\"status\":\"expired\",\"tier\":{(int)profile.Tier}"
                        + $",\"reason\":\"re-verification due {profile.RecheckDueAt:O} lapsed\"}}"
                ),
                cancellationToken
            );

            await eventBus.PublishAsync(
                new KycStatusChangedIntegrationEvent(
                    Guid.CreateVersion7(),
                    now,
                    profile.UserId,
                    (int)profile.Tier,
                    KycStatus.Expired.ToWireForm(),
                    "Re-verification period lapsed"
                ),
                cancellationToken
            );

            LogExpired(logger, profile.UserId, profile.RecheckDueAt);
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "KYC recheck worker is disabled (Kyc:Recheck:ScanIntervalSeconds=0)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "KYC recheck scan failed; will retry on next tick")]
    private static partial void LogScanFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "KYC profile for user {UserId} expired; re-verification was due {DueAt}"
    )]
    private static partial void LogExpired(ILogger logger, Guid userId, DateTimeOffset? dueAt);
}
