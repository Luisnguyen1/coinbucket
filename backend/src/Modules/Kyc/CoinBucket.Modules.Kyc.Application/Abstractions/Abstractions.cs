using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Abstractions;

/// <summary>The Kyc module's unit of work.</summary>
public interface IKycDbContext
{
    DbSet<KycProfile> KycProfiles { get; }

    DbSet<KycReview> KycReviews { get; }

    DbSet<KycLimit> KycLimits { get; }

    DbSet<KycWebhookEvent> KycWebhookEvents { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}

/// <summary>Outcome vocabulary shared by the provider abstraction and webhook payloads (KYC-002).</summary>
public enum KycProviderOutcome
{
    /// <summary>The provider has not produced a decision yet.</summary>
    Init = 0,

    Approved = 1,

    Rejected = 2,

    /// <summary>Escalated to the manual review queue (KYC-004).</summary>
    ReviewNeeded = 3,
}

/// <summary>Outcome as reported by the provider, with an optional human-readable reason.</summary>
public sealed record KycProviderResult(KycProviderOutcome Outcome, string? Reason);

/// <summary>
/// Verification provider abstraction (KYC-002). The simulated implementation is complete; a real
/// Sumsub/Onfido integration plugs in here — see docs/adr/0008-kyc-provider.md.
/// </summary>
public interface IKycProvider
{
    /// <summary>Registers an applicant at the provider and returns their applicant reference.</summary>
    Task<string> CreateApplicantAsync(Guid userId, KycTier tier, CancellationToken cancellationToken);

    /// <summary>Latest provider-side outcome for an applicant reference.</summary>
    Task<KycProviderResult> GetApplicantStatusAsync(string providerReference, CancellationToken cancellationToken);
}
