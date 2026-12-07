using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;

namespace CoinBucket.Modules.Kyc.Application.Profiles;

/// <summary>
/// Legacy profile shape kept for the current frontend while KYC-002-FE moves to the KYC-001 response.
/// The values are projected from the applicant and its latest verification.
/// </summary>
public sealed record KycProfileDto(
    Guid UserId,
    int Tier,
    string Status,
    string? ProviderReference,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    string? RejectionReason,
    DateTimeOffset? RecheckDueAt
)
{
    public static KycProfileDto From(KycApplicant applicant, KycVerification? latest) =>
        new(
            applicant.UserId,
            (int)applicant.CurrentTier,
            latest?.Status.ToWireForm() ?? "none",
            applicant.ProviderApplicantId,
            latest?.SubmittedAt,
            latest?.DecidedAt,
            latest?.ProviderComment,
            applicant.TierExpiresAt
        );
}
