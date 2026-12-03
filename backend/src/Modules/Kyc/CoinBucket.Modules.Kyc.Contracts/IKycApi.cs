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
    /// Checks <paramref name="amountUsd"/> (USD-equivalent) against the user's effective tier caps for
    /// an action ("trade" | "deposit" | "withdraw"). Until the Ledger module tracks usage, the requested
    /// amount is checked directly against the daily cap; later waves feed rolling usage in.
    /// </summary>
    Task<KycLimitCheckResult> CheckLimitsAsync(
        Guid userId,
        string action,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    );
}
