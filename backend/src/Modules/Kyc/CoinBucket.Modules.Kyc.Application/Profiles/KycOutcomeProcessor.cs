using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Kyc.Application.Profiles;

/// <summary>Application-wide wire forms (lowercase) for enums crossing API/event boundaries.</summary>
public static class KycStatusWire
{
    public static string ToWireForm(this KycStatus status) =>
        status switch
        {
            KycStatus.None => "none",
            KycStatus.Pending => "pending",
            KycStatus.InReview => "in_review",
            KycStatus.Approved => "approved",
            KycStatus.Rejected => "rejected",
            KycStatus.Expired => "expired",
            _ => status.ToString().ToLowerInvariant(),
        };
}

/// <summary>Plain options consumed by Application services; bound from configuration by Infrastructure.</summary>
public sealed class KycRecheckOptions
{
    /// <summary>How long an approval stays valid before re-verification is due (KYC-005).</summary>
    public TimeSpan Validity { get; init; } = TimeSpan.FromDays(365);
}

/// <summary>
/// The single state-transition engine (KYC-001/002): maps a provider outcome onto a profile, persists
/// the idempotency-fenced webhook event, audits the transition and publishes
/// <see cref="KycStatusChangedIntegrationEvent"/>. Both the webhook receiver and the simulated
/// decision endpoint funnel through here so dev/test exercise the production code path.
/// </summary>
public sealed partial class KycOutcomeProcessor(
    IKycDbContext db,
    IAuditLog auditLog,
    IEventBus eventBus,
    TimeProvider timeProvider,
    KycRecheckOptions recheckOptions,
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

        var profile = await db.KycProfiles.SingleOrDefaultAsync(
            p => p.ProviderReference == providerReference,
            cancellationToken
        );
        if (profile is null)
        {
            return KycErrors.ProfileNotFound;
        }

        var before = profile.Status.ToWireForm();
        var now = timeProvider.GetUtcNow();

        switch (outcome)
        {
            case KycProviderOutcome.Approved when profile.Status is KycStatus.Pending or KycStatus.InReview:
                profile.Approve(now, recheckOptions.Validity);
                break;
            case KycProviderOutcome.Rejected when profile.Status is KycStatus.Pending or KycStatus.InReview:
                profile.Reject(now, reason ?? "Rejected by provider");
                break;
            case KycProviderOutcome.ReviewNeeded when profile.Status is KycStatus.Pending or KycStatus.InReview:
                profile.MarkInReview(now);
                db.KycReviews.Add(KycReview.Create(profile.UserId, (int)profile.Tier, reason, now));
                break;
            default:
                // Init, a no-op for this state, or a stale event racing another decision: record it and move on.
                LogIgnoredOutcome(logger, eventId, profile.UserId, profile.Status.ToString(), outcome.ToString());
                break;
        }

        db.KycWebhookEvents.Add(KycWebhookEvent.Create(eventId, providerReference, payloadJson, now));
        await db.SaveChangesAsync(cancellationToken);

        var after = profile.Status.ToWireForm();
        if (before != after)
        {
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
                    $"{{\"status\":\"{after}\",\"tier\":{(int)profile.Tier}}}"
                ),
                cancellationToken
            );

            await eventBus.PublishAsync(
                new KycStatusChangedIntegrationEvent(
                    Guid.CreateVersion7(),
                    now,
                    profile.UserId,
                    (int)profile.Tier,
                    after,
                    reason
                ),
                cancellationToken
            );
        }

        return Result.Success();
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
