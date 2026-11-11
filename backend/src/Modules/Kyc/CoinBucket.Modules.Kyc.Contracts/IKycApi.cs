namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>A user's verification state, as other modules may read it. Null = no profile (treat as Tier 0).</summary>
public sealed record KycTierDto(int Tier, string Status);

/// <summary>Outcome of a limits check (KYC-003). <see cref="ReasonCode"/> is a stable code like "Kyc.LimitExceeded".</summary>
public sealed record KycLimitCheckResult(bool Allowed, int Tier, decimal? RemainingUsd, string? ReasonCode);

/// <summary>
/// In-process API other modules use to read KYC state (Trading/Wallet check limits before money moves).
/// Never reach into the Kyc module's tables directly.
/// </summary>
public interface IKycApi
{
    /// <summary>The user's tier and status, or null when they never applied (effective tier 0).</summary>
    Task<KycTierDto?> GetUserTierAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks <paramref name="amountUsd"/> (USD-equivalent) against the user's effective tier caps for
    /// an action ("trade" | "deposit" | "withdraw"). Until the Ledger module lands there is no usage
    /// tracking, so the requested amount is checked directly against the daily cap; later waves feed
    /// rolling usage in. Never throws for business failures.
    /// </summary>
    Task<KycLimitCheckResult> CheckLimitsAsync(
        Guid userId,
        string action,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    );
}
