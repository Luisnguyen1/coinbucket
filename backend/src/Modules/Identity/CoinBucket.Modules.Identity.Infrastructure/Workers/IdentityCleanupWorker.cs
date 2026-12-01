using CoinBucket.Modules.Identity.Infrastructure.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Infrastructure.Workers;

/// <summary>
/// Daily housekeeping for SEC-002/SEC-003: removes stale sessions and login attempts older than retention.
/// Deletes run in bounded batches.
/// </summary>
internal sealed partial class IdentityCleanupWorker(
    IServiceScopeFactory scopeFactory,
    TimeProvider timeProvider,
    ILogger<IdentityCleanupWorker> logger
) : BackgroundService
{
    private static readonly TimeSpan CleanupInterval = TimeSpan.FromDays(1);
    private static readonly TimeSpan Retention = TimeSpan.FromDays(90);
    private const int BatchSize = 500;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(CleanupInterval);
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await CleanupAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogCleanupFailed(logger, ex);
            }

            try
            {
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task CleanupAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();

        var now = timeProvider.GetUtcNow();
        var cutoff = now - Retention;

        while (!cancellationToken.IsCancellationRequested)
        {
            var ids = await db
                .UserSessions.Where(s =>
                    (s.RevokedAt != null && s.RevokedAt < cutoff)
                    || (
                        s.RevokedAt == null
                        && s.LastSeenAt < cutoff
                        && !db.RefreshTokens.Any(t => t.SessionId == s.Id && t.RevokedAt == null && t.ExpiresAt > now)
                    )
                )
                .OrderBy(s => s.Id)
                .Take(BatchSize)
                .Select(s => s.Id)
                .ToListAsync(cancellationToken);

            if (ids.Count == 0)
            {
                break;
            }

            var deleted = await db.UserSessions.Where(s => ids.Contains(s.Id)).ExecuteDeleteAsync(cancellationToken);
            if (deleted == 0)
            {
                break;
            }

            LogSessionsDeleted(logger, deleted);
        }

        while (!cancellationToken.IsCancellationRequested)
        {
            var attemptIds = await db
                .LoginAttempts.Where(a => a.OccurredAt < cutoff)
                .OrderBy(a => a.Id)
                .Take(BatchSize)
                .Select(a => a.Id)
                .ToListAsync(cancellationToken);

            if (attemptIds.Count == 0)
            {
                return;
            }

            var deleted = await db
                .LoginAttempts.Where(a => attemptIds.Contains(a.Id))
                .ExecuteDeleteAsync(cancellationToken);
            if (deleted == 0)
            {
                return;
            }

            LogLoginAttemptsDeleted(logger, deleted);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Identity session cleanup failed")]
    private static partial void LogCleanupFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} stale identity sessions")]
    private static partial void LogSessionsDeleted(ILogger logger, int count);

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} stale login attempts")]
    private static partial void LogLoginAttemptsDeleted(ILogger logger, int count);
}
