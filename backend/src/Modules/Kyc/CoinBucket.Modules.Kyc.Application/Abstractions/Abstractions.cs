using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;
using DomainWebhookEvent = CoinBucket.Modules.Kyc.Domain.Webhooks.KycWebhookEvent;

namespace CoinBucket.Modules.Kyc.Application.Abstractions;

/// <summary>The Kyc module's unit of work.</summary>
public interface IKycDbContext
{
    DbSet<KycApplicant> Applicants { get; }

    DbSet<KycVerification> Verifications { get; }

    DbSet<KycReview> KycReviews { get; }

    DbSet<ReviewNote> ReviewNotes { get; }

    DbSet<TierLimit> TierLimits { get; }

    DbSet<LimitUsage> LimitUsages { get; }

    DbSet<LimitConsumption> LimitConsumptions { get; }

    DbSet<DomainWebhookEvent> KycWebhookEvents { get; }

    DbSet<KycExpiryReminder> ExpiryReminders { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Outcome vocabulary shared by the result applier and the legacy webhook/simulate paths (KYC-002).</summary>
public enum KycProviderOutcome
{
    /// <summary>The provider has not produced a decision yet.</summary>
    Init = 0,

    Approved = 1,

    Rejected = 2,

    /// <summary>Escalated to the manual review queue (KYC-004).</summary>
    ReviewNeeded = 3,

    /// <summary>The provider asks the user to resubmit (RED + RETRY).</summary>
    ResubmissionRequested = 4,

    /// <summary>The applicant submitted the flow; waiting on the provider.</summary>
    Pending = 5,

    /// <summary>The provider put the applicant on hold for manual review.</summary>
    InReview = 6,
}

/// <summary>Outcome as reported by the provider, with an optional human-readable reason.</summary>
public sealed record KycProviderResult(KycProviderOutcome Outcome, string? Reason);
