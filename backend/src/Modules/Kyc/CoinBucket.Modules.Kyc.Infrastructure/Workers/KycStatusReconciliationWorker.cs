using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Webhooks;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Infrastructure.Locking;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using StackExchange.Redis;

namespace CoinBucket.Modules.Kyc.Infrastructure.Workers;

/// <summary>
/// Background reconciliation worker (KYC-002-BE2): finds verifications stuck in Pending/InReview
/// and queries the provider for the latest status. Leader-gated with a Redis advisory lock so only
/// one replica scans at a time.
/// </summary>
internal sealed partial class KycStatusReconciliationWorker(
    IServiceScopeFactory scopeFactory,
    IConnectionMultiplexer redis,
    IOptions<ReconciliationOptions> options,
    ILogger<KycStatusReconciliationWorker> logger
) : BackgroundService
{
    private readonly ReconciliationOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.IntervalMinutes == 0)
        {
            LogDisabled(logger);
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(_options.IntervalMinutes));

        do
        {
            try
            {
                var handle = await KycLeaderLock.TryAcquireAsync(
                    redis.GetDatabase(),
                    "coinbucket:kyc:reconciliation-leader",
                    TimeSpan.FromSeconds(300), // 5 min lease
                    stoppingToken
                );

                if (handle is null)
                {
                    continue;
                }

                await using (handle)
                {
                    await ReconcileAsync(stoppingToken);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogScanFailed(logger, ex);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ReconcileAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var db = services.GetRequiredService<IKycDbContext>();
        var applier = services.GetRequiredService<ProviderResultApplier>();
        var provider = services.GetRequiredService<IKycProvider>();
        var now = TimeProvider.System.GetUtcNow();
        var staleThreshold = now - TimeSpan.FromMinutes(_options.StaleAfterMinutes);

        var stale = await db
            .Verifications.Where(v =>
                (v.Status == VerificationStatus.Pending || v.Status == VerificationStatus.InReview)
                && v.UpdatedAt <= staleThreshold
            )
            .ToListAsync(cancellationToken);

        foreach (var verification in stale)
        {
            try
            {
                var applicant = await db.Applicants.FindAsync([verification.ApplicantId], cancellationToken);
                if (applicant?.ProviderApplicantId is null)
                {
                    continue;
                }

                var review = await provider.GetApplicantReviewAsync(applicant.ProviderApplicantId, cancellationToken);
                if (review.IsFailure)
                {
                    LogReconcileFailed(logger, verification.Id, review.Error.Code);
                    continue;
                }

                // Build a synthetic webhook event from the review
                var webhookEvent = new KycWebhookEvent(
                    EventKey: $"recon-{verification.Id:N}-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}",
                    Provider: provider.Name,
                    EventType: "applicantReviewed",
                    ProviderApplicantId: applicant.ProviderApplicantId,
                    ExternalUserId: verification.UserId.ToString("N"),
                    LevelName: verification.ProviderLevelName,
                    ReviewAnswer: review.Value.ReviewAnswer,
                    RejectType: review.Value.RejectType,
                    RejectLabels: review.Value.RejectLabels,
                    ClientComment: review.Value.ClientComment,
                    CorrelationId: null,
                    CreatedAt: now
                );

                var result = await applier.ApplyAsync(webhookEvent, cancellationToken);
                if (result.IsFailure)
                {
                    LogReconcileFailed(logger, verification.Id, result.Error.Code);
                }
                else
                {
                    LogReconciled(logger, verification.Id, verification.Status.ToString());
                }
            }
            catch (Exception ex)
            {
                LogReconcileException(logger, verification.Id, ex.Message);
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "KYC reconciliation worker is disabled (Kyc:Reconciliation:IntervalMinutes=0)"
    )]
    private static partial void LogDisabled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "KYC reconciliation scan failed; will retry on next tick")]
    private static partial void LogScanFailed(ILogger logger, Exception exception);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "KYC verification {VerificationId} reconciled; new status {Status}"
    )]
    private static partial void LogReconciled(ILogger logger, Guid verificationId, string status);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "KYC reconciliation failed for verification {VerificationId}: {ErrorCode}"
    )]
    private static partial void LogReconcileFailed(ILogger logger, Guid verificationId, string errorCode);

    [LoggerMessage(
        Level = LogLevel.Error,
        Message = "KYC reconciliation exception for verification {VerificationId}: {Error}"
    )]
    private static partial void LogReconcileException(ILogger logger, Guid verificationId, string error);
}
