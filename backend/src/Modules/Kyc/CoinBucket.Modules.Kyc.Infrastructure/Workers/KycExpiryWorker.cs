using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Application;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Npgsql;

namespace CoinBucket.Modules.Kyc.Infrastructure.Workers;

/// <summary>
/// KYC-005 expiry worker: reminds users before verification expiry and expires approved tiers once due.
/// Uses a Postgres advisory lock so only one API instance processes a scan at a time.
/// </summary>
internal sealed partial class KycExpiryWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<KycOptions> options,
    ILogger<KycExpiryWorker> logger
) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var scanIntervalSeconds = options.Value.Recheck.ScanIntervalSeconds;
        if (scanIntervalSeconds <= 0)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(scanIntervalSeconds));
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                LogScanFailed(logger, exception);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task RunOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<KycDbContext>();

        await using var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync(cancellationToken);
        }

        await using (var lockCommand = connection.CreateCommand())
        {
            lockCommand.CommandText = "select pg_try_advisory_lock(hashtext('kyc.expiry'));";
            var locked = (bool)(await lockCommand.ExecuteScalarAsync(cancellationToken))!;
            if (!locked)
            {
                return;
            }
        }

        try
        {
            await ProcessRemindersAsync(scope.ServiceProvider, cancellationToken);
            await ProcessExpiriesAsync(scope.ServiceProvider, cancellationToken);
        }
        finally
        {
            await using var unlock = connection.CreateCommand();
            unlock.CommandText = "select pg_advisory_unlock(hashtext('kyc.expiry'));";
            await unlock.ExecuteScalarAsync(cancellationToken);
        }
    }

    private async Task ProcessRemindersAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<IKycDbContext>();
        var eventBus = services.GetRequiredService<IEventBus>();
        var timeProvider = services.GetRequiredService<TimeProvider>();
        var recheck = services.GetRequiredService<KycRecheckOptions>();
        var now = timeProvider.GetUtcNow();

        foreach (var daysBefore in recheck.ReminderDaysBefore.Distinct().Where(d => d > 0))
        {
            var targetDate = DateOnly.FromDateTime(now.UtcDateTime.AddDays(daysBefore));
            var candidates = await db
                .Verifications.Where(v =>
                    v.Status == VerificationStatus.Approved
                    && v.ExpiresAt != null
                    && DateOnly.FromDateTime(v.ExpiresAt.Value.UtcDateTime) == targetDate
                )
                .Select(v => new
                {
                    v.Id,
                    v.UserId,
                    v.TargetTier,
                    ExpiresAt = v.ExpiresAt!.Value,
                })
                .ToListAsync(cancellationToken);

            foreach (var candidate in candidates)
            {
                var alreadySent = await db.ExpiryReminders.AnyAsync(
                    r => r.VerificationId == candidate.Id && r.DaysBefore == daysBefore,
                    cancellationToken
                );
                if (alreadySent)
                {
                    continue;
                }

                db.ExpiryReminders.Add(KycExpiryReminder.Create(candidate.Id, daysBefore, now));
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    // Unique (verification_id, days_before) means another instance sent it first.
                    DetachReminder(db, candidate.Id, daysBefore);
                    continue;
                }

                await eventBus.PublishAsync(
                    new KycVerificationExpiringIntegrationEvent(
                        Guid.CreateVersion7(),
                        now,
                        candidate.UserId,
                        candidate.Id,
                        (KycTier)(int)candidate.TargetTier,
                        candidate.ExpiresAt,
                        daysBefore
                    ),
                    cancellationToken
                );
            }
        }
    }

    private async Task ProcessExpiriesAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        var db = services.GetRequiredService<IKycDbContext>();
        var statusChanger = services.GetRequiredService<KycStatusChanger>();
        var timeProvider = services.GetRequiredService<TimeProvider>();
        var now = timeProvider.GetUtcNow();

        var expired = await db
            .Applicants.Where(a => a.CurrentTier != Tier.Tier0 && a.TierExpiresAt != null && a.TierExpiresAt <= now)
            .ToListAsync(cancellationToken);

        foreach (var applicant in expired)
        {
            var result = await statusChanger.ExpireTierAsync(
                applicant,
                new KycActor(AuditActorType.System, null),
                "expired",
                cancellationToken: cancellationToken
            );

            if (result.IsFailure)
            {
                LogExpiryFailed(logger, applicant.UserId, result.Error.Code);
            }
            else
            {
                LogTierDowngraded(logger, applicant.UserId);
            }
        }
    }

    private static void DetachReminder(IKycDbContext db, Guid verificationId, int daysBefore)
    {
        if (db is DbContext context)
        {
            var tracked = context
                .ChangeTracker.Entries<KycExpiryReminder>()
                .FirstOrDefault(e => e.Entity.VerificationId == verificationId && e.Entity.DaysBefore == daysBefore);
            if (tracked is not null)
            {
                tracked.State = EntityState.Detached;
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC expiry worker disabled (Kyc:Recheck:ScanIntervalSeconds is 0)")]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "KYC expiry scan failed")]
    private static partial void LogScanFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "KYC expiry could not downgrade user {UserId}: {Reason}")]
    private static partial void LogExpiryFailed(ILogger logger, Guid userId, string reason);

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC tier downgraded for user {UserId} after expiry")]
    private static partial void LogTierDowngraded(ILogger logger, Guid userId);
}
