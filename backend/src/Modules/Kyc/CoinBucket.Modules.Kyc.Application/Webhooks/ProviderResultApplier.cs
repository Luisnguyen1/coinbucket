using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using DomainKycWebhookEvent = CoinBucket.Modules.Kyc.Domain.Webhooks.KycWebhookEvent;

namespace CoinBucket.Modules.Kyc.Application.Webhooks;

/// <summary>
/// Applies provider webhook outcomes to the verification state machine (KYC-002-BE2). Every transition
/// goes through <see cref="KycStatusChanger"/> so audits and integration events are never skipped.
/// </summary>
public sealed partial class ProviderResultApplier(
    IKycDbContext db,
    KycStatusChanger statusChanger,
    KycRecheckOptions recheckOptions,
    IKycProvider provider,
    TimeProvider timeProvider,
    ILogger<ProviderResultApplier> logger
)
{
    public async Task<Result> ApplyAsync(KycWebhookEvent webhookEvent, CancellationToken cancellationToken)
    {
        // Idempotency: event key is SHA-256 of raw body. Insert into kyc.provider_webhook_events
        // with ON CONFLICT DO NOTHING; if already processed, return success.
        var isNew = await TryRecordEventAsync(webhookEvent, cancellationToken);
        if (!isNew)
        {
            LogDuplicateEvent(logger, webhookEvent.EventKey);
            return Result.Success();
        }

        // Find the applicant and active verification
        var applicant = await db.Applicants.SingleOrDefaultAsync(
            a => a.ProviderApplicantId == webhookEvent.ProviderApplicantId,
            cancellationToken
        );

        if (applicant is null)
        {
            LogIgnoredOutcome(logger, webhookEvent.EventKey, Guid.Empty, "no applicant", webhookEvent.EventType);
            await MarkEventProcessedAsync(webhookEvent.EventKey, "Ignored", cancellationToken: cancellationToken);
            return Result.Success();
        }

        var verification = await db
            .Verifications.Where(v =>
                v.ApplicantId == applicant.Id
                && v.TargetTier == applicant.EnsureTierPrerequisiteForLevel(webhookEvent.LevelName)
                && (
                    v.Status == VerificationStatus.Initiated
                    || v.Status == VerificationStatus.Pending
                    || v.Status == VerificationStatus.InReview
                    || v.Status == VerificationStatus.ResubmissionRequested
                )
            )
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (verification is null)
        {
            LogIgnoredOutcome(
                logger,
                webhookEvent.EventKey,
                applicant.UserId,
                "no active verification",
                webhookEvent.EventType
            );
            await MarkEventProcessedAsync(webhookEvent.EventKey, "Ignored", cancellationToken: cancellationToken);
            return Result.Success();
        }

        var now = timeProvider.GetUtcNow();
        var actor = new KycActor(AuditActorType.Provider, null);

        // Map webhook event type + reviewAnswer/rejectType to verification status
        var transitionResult = await ApplyTransitionAsync(verification, webhookEvent, actor, now, cancellationToken);
        if (transitionResult.IsFailure)
        {
            if (transitionResult.Error.Code == KycErrors.InvalidStatusTransition.Code)
            {
                LogIgnoredOutcome(
                    logger,
                    webhookEvent.EventKey,
                    verification.UserId,
                    verification.Status.ToString(),
                    webhookEvent.EventType
                );
                await MarkEventProcessedAsync(
                    webhookEvent.EventKey,
                    "Ignored",
                    transitionResult.Error.Code,
                    cancellationToken
                );
                return Result.Success();
            }

            await MarkEventProcessedAsync(
                webhookEvent.EventKey,
                "Failed",
                transitionResult.Error.Code,
                cancellationToken
            );
            return transitionResult;
        }

        await MarkEventProcessedAsync(webhookEvent.EventKey, "Processed", cancellationToken: cancellationToken);
        return Result.Success();
    }

    private async Task<Result> ApplyTransitionAsync(
        KycVerification verification,
        KycWebhookEvent webhookEvent,
        KycActor actor,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        // Event types we handle: applicantPending, applicantOnHold, applicantReviewed
        var eventType = webhookEvent.EventType;
        var reviewAnswer = webhookEvent.ReviewAnswer;
        var rejectType = webhookEvent.RejectType;

        // Ensure we pass through Pending at least once before terminal/review decisions.
        if (
            verification.Status is VerificationStatus.Initiated or VerificationStatus.ResubmissionRequested
            && eventType is "applicantOnHold" or "applicantReviewed"
        )
        {
            var pending = await statusChanger.TransitionAsync(
                verification,
                VerificationStatus.Pending,
                actor,
                "Submitted to provider",
                null,
                null,
                null,
                cancellationToken
            );
            if (pending.IsFailure && pending.Error.Code != KycErrors.InvalidStatusTransition.Code)
            {
                return pending;
            }
        }

        switch (eventType)
        {
            case "applicantPending":
                // User submitted docs, waiting for provider review
                if (verification.Status == VerificationStatus.Initiated)
                {
                    return await statusChanger.TransitionAsync(
                        verification,
                        VerificationStatus.Pending,
                        actor,
                        "Submitted to provider",
                        null,
                        null,
                        null,
                        cancellationToken
                    );
                }
                return Result.Success();

            case "applicantOnHold":
                // Escalated to manual review queue (KYC-004)
                if (verification.Status is VerificationStatus.Initiated or VerificationStatus.Pending)
                {
                    return await statusChanger.TransitionAsync(
                        verification,
                        VerificationStatus.InReview,
                        actor,
                        "Escalated to manual review",
                        null,
                        null,
                        null,
                        cancellationToken
                    );
                }
                return Result.Success();

            case "applicantReviewed":
                // Final decision from provider
                if (reviewAnswer == "GREEN")
                {
                    // Approved - grant tier and set expiry capped by the identity document expiry
                    var expiry = await ResolveApprovalExpiryAsync(verification, webhookEvent, now, cancellationToken);
                    return await statusChanger.TransitionAsync(
                        verification,
                        VerificationStatus.Approved,
                        actor,
                        webhookEvent.ClientComment,
                        expiry,
                        null,
                        null,
                        cancellationToken
                    );
                }
                else if (reviewAnswer == "RED")
                {
                    if (rejectType == "RETRY")
                    {
                        return await statusChanger.TransitionAsync(
                            verification,
                            VerificationStatus.ResubmissionRequested,
                            actor,
                            webhookEvent.ClientComment,
                            null,
                            null,
                            null,
                            cancellationToken
                        );
                    }
                    else // FINAL or unknown
                    {
                        return await statusChanger.TransitionAsync(
                            verification,
                            VerificationStatus.Rejected,
                            actor,
                            webhookEvent.ClientComment,
                            null,
                            null,
                            null,
                            cancellationToken
                        );
                    }
                }
                break;
        }

        // Unknown event type or no state change needed - mark as ignored
        LogIgnoredOutcome(
            logger,
            webhookEvent.EventKey,
            verification.UserId,
            verification.Status.ToString(),
            eventType
        );
        return Result.Success();
    }

    /// <summary>
    /// Approval expiry is the tier validity window, capped by the identity document expiry when the
    /// provider reports one (KYC-002-BE2). A failed review lookup falls back to the tier window.
    /// </summary>
    private async Task<DateTimeOffset> ResolveApprovalExpiryAsync(
        KycVerification verification,
        KycWebhookEvent webhookEvent,
        DateTimeOffset now,
        CancellationToken cancellationToken
    )
    {
        var grantedExpiry = now + recheckOptions.ValidityFor(verification.TargetTier);

        if (string.IsNullOrWhiteSpace(webhookEvent.ProviderApplicantId))
        {
            return grantedExpiry;
        }

        var review = await provider.GetApplicantReviewAsync(webhookEvent.ProviderApplicantId, cancellationToken);
        if (review.IsFailure)
        {
            LogReviewUnavailable(logger, webhookEvent.EventKey, review.Error.Code);
            return grantedExpiry;
        }

        return
            review.Value.DocumentValidUntil is { } documentValidUntil
            && documentValidUntil > now
            && documentValidUntil < grantedExpiry
            ? documentValidUntil
            : grantedExpiry;
    }

    private async Task<bool> TryRecordEventAsync(KycWebhookEvent webhookEvent, CancellationToken cancellationToken)
    {
        var exists = await db.KycWebhookEvents.AnyAsync(e => e.Id == webhookEvent.EventKey, cancellationToken);
        if (exists)
        {
            return false;
        }

        var entity = DomainKycWebhookEvent.Create(
            webhookEvent.EventKey,
            webhookEvent.Provider,
            webhookEvent.EventType,
            webhookEvent.ProviderApplicantId,
            timeProvider.GetUtcNow()
        );
        db.KycWebhookEvents.Add(entity);

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            // Concurrent insert - another request beat us
            return false;
        }
    }

    private async Task MarkEventProcessedAsync(
        string eventKey,
        string status,
        string? error = null,
        CancellationToken cancellationToken = default
    )
    {
        var entity = await db.KycWebhookEvents.FindAsync([eventKey], cancellationToken);
        if (entity is not null)
        {
            entity.MarkProcessed(status, error, timeProvider.GetUtcNow());
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateConcurrencyException)
            {
                // Ignore - the entity was already updated
            }
        }
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "KYC webhook event {EventKey} could not fetch the provider review ({ErrorCode}); using the tier validity window"
    )]
    private static partial void LogReviewUnavailable(ILogger logger, string eventKey, string errorCode);

    [LoggerMessage(Level = LogLevel.Information, Message = "KYC webhook event {EventKey} already processed; ignoring")]
    private static partial void LogDuplicateEvent(ILogger logger, string eventKey);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "KYC webhook event {EventKey} for user {UserId} with status {Status} and type {EventType} needs no transition; event recorded only"
    )]
    private static partial void LogIgnoredOutcome(
        ILogger logger,
        string eventKey,
        Guid userId,
        string status,
        string eventType
    );
}

/// <summary>Helper extension on KycApplicant to find target tier from provider level name.</summary>
internal static class KycApplicantExtensions
{
    public static Tier EnsureTierPrerequisiteForLevel(this KycApplicant applicant, string? levelName)
    {
        // Map level name back to tier - this is a simplified mapping
        // In production, you'd want a proper reverse lookup from config
        return levelName switch
        {
            "basic-kyc-level" or "basic-kyc" => Tier.Tier1,
            "advanced-kyc-level" or "advanced-kyc" => Tier.Tier2,
            _ => Tier.Tier1, // Default fallback
        };
    }
}
