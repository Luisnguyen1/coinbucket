using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Webhooks;

namespace CoinBucket.Modules.Kyc.Application.Abstractions;

/// <summary>Applicant reference returned by a provider after registration (KYC-002).</summary>
public sealed record ProviderApplicant(string Id, string LevelName);

/// <summary>Short-lived token the web/mobile SDK uses to open the provider's verification flow.</summary>
public sealed record ProviderAccessToken(string Token, DateTimeOffset ExpiresAt);

/// <summary>Provider-side review state (Sumsub's reviewStatus).</summary>
public enum ProviderReviewStatus
{
    Init = 0,

    Pending = 1,

    Prechecked = 2,

    Queued = 3,

    Completed = 4,

    Unknown = 5,
}

/// <summary>Last provider verdict for one applicant. Never carries documents, only review metadata.</summary>
public sealed record ProviderApplicantReview(
    ProviderReviewStatus ReviewStatus,
    string? ReviewAnswer,
    string? RejectType,
    IReadOnlyList<string> RejectLabels,
    string? ClientComment,
    DateTimeOffset? DocumentValidUntil
);

/// <summary>
/// Verification provider abstraction (KYC-002). Implementations: Sumsub in production, Fake for dev and
/// integration tests. Provider mappings (tier → level) live in configuration, not in this interface.
/// </summary>
public interface IKycProvider
{
    /// <summary>Stable provider name stored on verifications and webhook events (e.g. "sumsub", "fake").</summary>
    string Name { get; }

    /// <summary>Registers an applicant at the provider and returns their applicant reference.</summary>
    Task<Result<ProviderApplicant>> CreateApplicantAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    );

    /// <summary>Creates a short-lived SDK access token for an applicant level.</summary>
    Task<Result<ProviderAccessToken>> CreateAccessTokenAsync(
        Guid userId,
        string levelName,
        CancellationToken cancellationToken
    );

    /// <summary>Reads the latest provider review for reconciliation (KYC-005).</summary>
    Task<Result<ProviderApplicantReview>> GetApplicantReviewAsync(
        string providerApplicantId,
        CancellationToken cancellationToken
    );

    /// <summary>
    /// Verifies the webhook signature over the raw body and parses the event (KYC-002-BE2). Implementations
    /// must never log the body and must return <c>Kyc.InvalidWebhookSignature</c> on any mismatch.
    /// </summary>
    Result<KycWebhookEvent> ParseWebhook(
        ReadOnlySpan<byte> rawBody,
        IReadOnlyDictionary<string, string> headers
    );
}

/// <summary>Tier → provider level mapping, bound from <c>Kyc:Sumsub:Levels</c>.</summary>
public sealed record KycProviderLevels(string Tier1LevelName, string Tier2LevelName, int AccessTokenTtlSeconds = 600)
{
    public string ForTier(Domain.Applicants.Tier tier) =>
        tier switch
        {
            Domain.Applicants.Tier.Tier1 => Tier1LevelName,
            Domain.Applicants.Tier.Tier2 => Tier2LevelName,
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Tier 0 has no provider level."),
        };
}
