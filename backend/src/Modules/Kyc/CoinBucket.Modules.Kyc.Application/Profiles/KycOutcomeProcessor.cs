using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainKycWebhookEvent = CoinBucket.Modules.Kyc.Domain.Webhooks.KycWebhookEvent;

namespace CoinBucket.Modules.Kyc.Application.Profiles;

/// <summary>Plain options consumed by Application services; bound from configuration by Infrastructure.</summary>
public sealed class KycRecheckOptions
{
    /// <summary>How long a Tier1 approval stays valid before re-verification is due (KYC-005).</summary>
    public TimeSpan Tier1Validity { get; init; } = TimeSpan.FromDays(730);

    /// <summary>How long a Tier2 approval stays valid before re-verification is due (KYC-005).</summary>
    public TimeSpan Tier2Validity { get; init; } = TimeSpan.FromDays(365);

    /// <summary>Days before expiry to send reminders (KYC-005).</summary>
    public IReadOnlyList<int> ReminderDaysBefore { get; init; } = [30, 7, 1];

    /// <summary>Grace period after compliance requests re-verification (KYC-005).</summary>
    public int GracePeriodDays { get; init; } = 14;

    /// <summary>Validity window for the tier the verification was granted for.</summary>
    public TimeSpan ValidityFor(Tier tier) => tier == Tier.Tier2 ? Tier2Validity : Tier1Validity;
}

/// <summary>
/// Maps a provider outcome onto the active verification (KYC-002). Both the webhook receiver and the
/// simulated decision endpoint funnel through here, and every status change goes through
/// <see cref="KycStatusChanger"/> so audits and integration events are never skipped.
/// </summary>
public sealed partial class KycOutcomeProcessor(
    IKycDbContext db,
    KycStatusChanger statusChanger,
    KycRecheckOptions recheckOptions,
    TimeProvider timeProvider,
    ILogger<KycOutcomeProcessor> logger
)
{
    public async Task<Result> ProcessAsync(
        string eventId,
        string providerReference,
        KycProviderOutcome outcome,
        string? reason,
        string? payloadJson,
        CancellationToken cancellationToken
    )
    {
        // Idempotency fence: the event row's PK makes replays no-ops.
        if (await db.KycWebhookEvents.AnyAsync(e => e.Id == eventId, cancellationToken))
        {
            LogDuplicateEvent(logger, eventId);
            return Result.Success();
        }

        var applicant = await db.Applicants.SingleOrDefaultAsync(
            a => a.ProviderApplicantId == providerReference,
            cancellationToken
        );
        var verification = applicant is null
            ? null
            : await db
                .Verifications.Where(v =>
                    v.ApplicantId == applicant.Id
                    && (
                        v.Status == VerificationStatus.Initiated
                        || v.Status == VerificationStatus.Pending
                        || v.Status == VerificationStatus.InReview
                    )
                )
                .OrderByDescending(v => v.CreatedAt)
                .FirstOrDefaultAsync(cancellationToken);

        if (applicant is null || verification is null)
        {
            LogIgnoredOutcome(logger, eventId, Guid.Empty, "missing", outcome.ToString());
            await RecordEventAsync(eventId, providerReference, cancellationToken);
            return Result.Success();
        }

        var now = timeProvider.GetUtcNow();

        if (verification.Status == VerificationStatus.Initiated)
        {
            var submitted = await statusChanger.TransitionAsync(
                verification,
                VerificationStatus.Pending,
                new KycActor(AuditActorType.Provider, null),
                "Submitted to provider",
                cancellationToken: cancellationToken
            );
            if (submitted.IsFailure)
            {
                LogIgnoredOutcome(
                    logger,
                    eventId,
                    applicant.UserId,
                    verification.Status.ToString(),
                    outcome.ToString()
                );
                await RecordEventAsync(eventId, providerReference, cancellationToken);
                return Result.Success();
            }
        }

        switch (outcome)
        {
            case KycProviderOutcome.Approved:
                await statusChanger.TransitionAsync(
                    verification,
                    VerificationStatus.Approved,
                    new KycActor(AuditActorType.Provider, null),
                    reason,
                    now + recheckOptions.ValidityFor(verification.TargetTier),
                    cancellationToken: cancellationToken
                );
                break;

            case KycProviderOutcome.Rejected:
                await statusChanger.TransitionAsync(
                    verification,
                    VerificationStatus.Rejected,
                    new KycActor(AuditActorType.Provider, null),
                    reason ?? "Rejected by provider",
                    cancellationToken: cancellationToken
                );
                break;

            case KycProviderOutcome.ReviewNeeded:
                db.KycReviews.Add(
                    KycReview.Create(applicant.UserId, verification.Id, (int)verification.TargetTier, reason, now)
                );
                await statusChanger.TransitionAsync(
                    verification,
                    VerificationStatus.InReview,
                    new KycActor(AuditActorType.Provider, null),
                    reason,
                    cancellationToken: cancellationToken
                );
                break;

            default:
                // Init or a no-op for this state; record it and move on.
                LogIgnoredOutcome(
                    logger,
                    eventId,
                    applicant.UserId,
                    verification.Status.ToString(),
                    outcome.ToString()
                );
                break;
        }

        await RecordEventAsync(eventId, providerReference, cancellationToken);
        return Result.Success();
    }

    private async Task RecordEventAsync(string eventId, string providerReference, CancellationToken cancellationToken)
    {
        if (await db.KycWebhookEvents.AnyAsync(e => e.Id == eventId, cancellationToken))
        {
            return;
        }

        db.KycWebhookEvents.Add(
            DomainKycWebhookEvent.Create(eventId, "legacy", "legacy", providerReference, timeProvider.GetUtcNow())
        );
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent delivery inserted the same event id; it is already handled.
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC webhook event {EventId} already processed; ignoring")]
    private static partial void LogDuplicateEvent(ILogger logger, string eventId);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "KYC outcome {Outcome} for user {UserId} in status {Status} needs no transition; event {EventId} recorded only"
    )]
    private static partial void LogIgnoredOutcome(
        ILogger logger,
        string eventId,
        Guid userId,
        string status,
        string outcome
    );
}
