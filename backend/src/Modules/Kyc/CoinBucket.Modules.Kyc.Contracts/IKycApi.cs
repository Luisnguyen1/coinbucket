using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>A user's KYC state as other modules may read it (KYC-001).</summary>
public sealed record KycStatusDto(
    Guid UserId,
    KycTier Tier,
    bool EmailVerified,
    KycVerificationState? LatestStatus,
    KycTier? PendingTargetTier,
    DateTimeOffset? TierExpiresAt
);

/// <summary>A user's tier and status, as other modules may read it. Null = no applicant (treat as Tier 0).</summary>
public sealed record KycTierDto(int Tier, string Status);

/// <summary>Outcome of a limits check (KYC-003). <see cref="ReasonCode"/> is a stable code like "Kyc.LimitExceeded".</summary>
public sealed record KycLimitCheckResult(bool Allowed, int Tier, decimal? RemainingUsd, string? ReasonCode);

/// <summary>
/// One operation × period limit for a user (KYC-003). Amounts are invariant strings; a null cap means
/// unlimited and a null remaining means the same. Usage is cumulative over the current UTC period.
/// </summary>
public sealed record KycLimitUsageDto(
    string Operation,
    string Period,
    string? MaxAmountUsd,
    string UsedAmountUsd,
    string? RemainingAmountUsd
);

/// <summary>
/// In-process API other modules use to read KYC state (Trading/Wallet check limits before money moves).
/// Never reach into the Kyc module's tables directly.
/// </summary>
public interface IKycApi
{
    /// <summary>The user's tier, email state and latest verification (KYC-001), or null when they have no applicant.</summary>
    Task<KycStatusDto?> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>The user's tier and status, or null when they never applied (effective tier 0).</summary>
    Task<KycTierDto?> GetUserTierAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks <paramref name="amountUsd"/> (USD-equivalent) against the user's tier caps and rolling usage
    /// without consuming anything. Fails with Kyc.LimitExceeded or Kyc.TierInsufficient.
    /// </summary>
    Task<Result> CheckLimitAsync(
        Guid userId,
        KycLimitOperation operation,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Atomically records <paramref name="amountUsd"/> consumption against both the daily and monthly
    /// caps. Idempotent by <paramref name="referenceId"/>: a repeated call deducts nothing more.
    /// </summary>
    Task<Result> ConsumeLimitAsync(
        Guid userId,
        KycLimitOperation operation,
        decimal amountUsd,
        string referenceId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Gives back a previously consumed amount (e.g. a cancelled withdrawal). Idempotent.</summary>
    Task ReleaseLimitAsync(string referenceId, CancellationToken cancellationToken = default);

    /// <summary>The user's current tier caps and usage for every operation and period.</summary>
    Task<IReadOnlyList<KycLimitUsageDto>> GetLimitsAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Legacy string-based check kept for existing callers ("trade" | "deposit" | "withdraw"). Prefer
    /// <see cref="CheckLimitAsync"/>.
    /// </summary>
    Task<KycLimitCheckResult> CheckLimitsAsync(
        Guid userId,
        string action,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    );
}
