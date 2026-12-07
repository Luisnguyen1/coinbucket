using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Status;

/// <summary>Who triggered a KYC state change; carried into the audit trail.</summary>
public sealed record KycActor(AuditActorType Type, Guid? Id);

/// <summary>
/// The single place that applies verification transitions (KYC-001/002/005). It validates the state
/// machine, updates the applicant tier, saves once, writes before/after audits and publishes the tier
/// and verification integration events. Every other handler must funnel through here.
/// </summary>
public sealed class KycStatusChanger(
    IKycDbContext db,
    IAuditLog auditLog,
    IEventBus eventBus,
    TimeProvider timeProvider
)
{
    public async Task<Result> TransitionAsync(
        KycVerification verification,
        VerificationStatus next,
        KycActor actor,
        string? reason = null,
        DateTimeOffset? expiresAt = null,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default
    )
    {
        var applicant = await db.Applicants.SingleOrDefaultAsync(
            applicant => applicant.Id == verification.ApplicantId,
            cancellationToken
        );
        if (applicant is null)
        {
            return KycErrors.ApplicantNotFound;
        }

        var now = timeProvider.GetUtcNow();
        var previousStatus = verification.Status;
        var previousTier = applicant.CurrentTier;

        var transitioned = verification.TransitionTo(next, now);
        if (transitioned.IsFailure)
        {
            return transitioned;
        }

        if (next == VerificationStatus.Approved)
        {
            var granted = applicant.GrantTier(verification.TargetTier, expiresAt, now);
            if (granted.IsFailure)
            {
                // Leave the aggregate unchanged: nothing has been saved yet.
                return granted;
            }

            if (expiresAt is { } expiry)
            {
                verification.SetExpiry(expiry, now);
            }
        }
        else if (
            next == VerificationStatus.Expired
            && applicant.CurrentTier != Tier.Tier0
            && verification.TargetTier == applicant.CurrentTier
        )
        {
            var downgraded = applicant.DowngradeTo(PreviousTier(applicant.CurrentTier), now);
            if (downgraded.IsFailure)
            {
                return downgraded;
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return KycErrors.ConcurrentUpdate;
        }

        var tierChanged = applicant.CurrentTier != previousTier;

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.VerificationStatusChanged,
                actor.Type,
                actor.Id,
                "KycVerification",
                verification.UserId,
                ipAddress,
                userAgent,
                Json(previousStatus, previousTier, reason),
                Json(verification.Status, applicant.CurrentTier, reason)
            ),
            cancellationToken
        );

        if (tierChanged)
        {
            await auditLog.AppendAsync(
                new AuditEntryInput(
                    KycAuditActions.TierChanged,
                    actor.Type,
                    actor.Id,
                    "KycApplicant",
                    verification.UserId,
                    ipAddress,
                    userAgent,
                    $"{{\"tier\":\"{previousTier}\"}}",
                    $"{{\"tier\":\"{applicant.CurrentTier}\",\"reason\":\"{Escape(reason)}\"}}"
                ),
                cancellationToken
            );
        }

        await eventBus.PublishAsync(
            new KycVerificationStatusChangedIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                verification.UserId,
                verification.Id,
                verification.TargetTier.ToContract(),
                verification.Status.ToContract()
            ),
            cancellationToken
        );

        if (tierChanged)
        {
            await eventBus.PublishAsync(
                new KycTierChangedIntegrationEvent(
                    Guid.CreateVersion7(),
                    now,
                    verification.UserId,
                    previousTier.ToContract(),
                    applicant.CurrentTier.ToContract(),
                    reason ?? "Verification status changed"
                ),
                cancellationToken
            );

            // Compatibility for existing Notifications templates and consumers of the pre-KYC-001 event.
            await eventBus.PublishAsync(
                new KycStatusChangedIntegrationEvent(
                    Guid.CreateVersion7(),
                    now,
                    verification.UserId,
                    (int)applicant.CurrentTier,
                    verification.Status.ToWireForm(),
                    reason
                ),
                cancellationToken
            );
        }

        return Result.Success();
    }

    private static Tier PreviousTier(Tier tier) =>
        tier switch
        {
            Tier.Tier2 => Tier.Tier1,
            _ => Tier.Tier0,
        };

    /// <summary>
    /// Expires an applicant's current tier (KYC-005). Marks the matching approved verification Expired
    /// if one exists, drops the tier, audits and publishes the same events as any other transition.
    /// </summary>
    public async Task<Result> ExpireTierAsync(
        KycApplicant applicant,
        KycActor actor,
        string reason,
        string? ipAddress = null,
        string? userAgent = null,
        CancellationToken cancellationToken = default
    )
    {
        var now = timeProvider.GetUtcNow();
        var previousTier = applicant.CurrentTier;
        var verification = await db
            .Verifications.Where(v => v.ApplicantId == applicant.Id && v.TargetTier == previousTier)
            .OrderByDescending(v => v.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var downgraded = applicant.DowngradeTo(PreviousTier(previousTier), now);
        if (downgraded.IsFailure)
        {
            return downgraded;
        }

        if (verification is not null && verification.Status == VerificationStatus.Approved)
        {
            var expired = verification.TransitionTo(VerificationStatus.Expired, now);
            if (expired.IsFailure)
            {
                return expired;
            }
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return KycErrors.ConcurrentUpdate;
        }

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.TierChanged,
                actor.Type,
                actor.Id,
                "KycApplicant",
                applicant.UserId,
                ipAddress,
                userAgent,
                $"{{\"tier\":\"{previousTier}\"}}",
                $"{{\"tier\":\"{applicant.CurrentTier}\",\"reason\":\"{Escape(reason)}\"}}"
            ),
            cancellationToken
        );

        await auditLog.AppendAsync(
            new AuditEntryInput(
                KycAuditActions.TierDowngraded,
                actor.Type,
                actor.Id,
                "KycApplicant",
                applicant.UserId,
                ipAddress,
                userAgent,
                $"{{\"tier\":\"{previousTier}\"}}",
                $"{{\"tier\":\"{applicant.CurrentTier}\",\"reason\":\"{Escape(reason)}\"}}"
            ),
            cancellationToken
        );

        if (verification is not null)
        {
            await auditLog.AppendAsync(
                new AuditEntryInput(
                    KycAuditActions.VerificationStatusChanged,
                    actor.Type,
                    actor.Id,
                    "KycVerification",
                    applicant.UserId,
                    ipAddress,
                    userAgent,
                    $"{{\"status\":\"{VerificationStatus.Approved}\",\"tier\":\"{previousTier}\"}}",
                    $"{{\"status\":\"{VerificationStatus.Expired}\",\"tier\":\"{applicant.CurrentTier}\"}}"
                ),
                cancellationToken
            );

            await eventBus.PublishAsync(
                new KycVerificationStatusChangedIntegrationEvent(
                    Guid.CreateVersion7(),
                    now,
                    applicant.UserId,
                    verification.Id,
                    verification.TargetTier.ToContract(),
                    KycVerificationState.Expired
                ),
                cancellationToken
            );
        }

        await eventBus.PublishAsync(
            new KycTierChangedIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                applicant.UserId,
                previousTier.ToContract(),
                applicant.CurrentTier.ToContract(),
                reason
            ),
            cancellationToken
        );

        await eventBus.PublishAsync(
            new KycStatusChangedIntegrationEvent(
                Guid.CreateVersion7(),
                now,
                applicant.UserId,
                (int)applicant.CurrentTier,
                "expired",
                reason
            ),
            cancellationToken
        );

        return Result.Success();
    }

    private static string Json(VerificationStatus status, Tier tier, string? reason) =>
        $"{{\"status\":\"{status}\",\"tier\":\"{tier}\",\"reason\":\"{Escape(reason)}\"}}";

    private static string Escape(string? value) => (value ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
}
