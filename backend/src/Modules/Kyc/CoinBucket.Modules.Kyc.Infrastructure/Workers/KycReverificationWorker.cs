using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Infrastructure.Locking;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Kyc.Infrastructure.Workers;

/// <summary>
/// Background re-verification worker (KYC-005): applicants whose tier expiry passed are downgraded and
/// their approved verification is marked Expired through <see cref="KycStatusChanger"/>, which audits and
/// publishes the events. Leader-gated with a short Redis lease so only one replica scans.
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
                    await ExpireDueApplicantsAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogScanFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ExpireDueApplicantsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<IKycDbContext>();
        var statusChanger = services.GetRequiredService<KycStatusChanger>();
        var now = TimeProvider.System.GetUtcNow();

        var due = await db
            .Applicants.Where(a => a.CurrentTier != Tier.Tier0 && a.TierExpiresAt != null && a.TierExpiresAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var applicant in due)
        {
            var expired = await statusChanger.ExpireTierAsync(
                applicant,
                new KycActor(AuditActorType.System, null),
                "Re-verification period lapsed",
                cancellationToken: cancellationToken
            );

            if (expired.IsFailure)
            {
                LogExpireFailed(logger, applicant.UserId, expired.Error.Code);
            }
            else
            {
                LogExpired(logger, applicant.UserId, applicant.TierExpiresAt);
            }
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

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not expire KYC tier for user {UserId}: {ErrorCode}")]
    private static partial void LogExpireFailed(ILogger logger, Guid userId, string errorCode);
}
