using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using CoinBucket.Modules.Kyc.Domain.Webhooks;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Abstractions;

/// <summary>The Kyc module's unit of work.</summary>
public interface IKycDbContext
{
    DbSet<KycApplicant> Applicants { get; }

    DbSet<KycVerification> Verifications { get; }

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
/// Verification provider abstraction (KYC-002). KYC-002-BE replaces the simulated-only surface with
/// Sumsub applicant creation, access tokens and webhook parsing.
/// </summary>
public interface IKycProvider
{
    /// <summary>Stable provider name stored on verifications and webhook events (e.g. "sumsub", "fake").</summary>
    string Name { get; }

    /// <summary>Registers an applicant at the provider and returns their applicant reference.</summary>
    Task<string> CreateApplicantAsync(Guid userId, Tier tier, CancellationToken cancellationToken);

    /// <summary>Latest provider-side outcome for an applicant reference.</summary>
    Task<KycProviderResult> GetApplicantStatusAsync(string providerReference, CancellationToken cancellationToken);
}
