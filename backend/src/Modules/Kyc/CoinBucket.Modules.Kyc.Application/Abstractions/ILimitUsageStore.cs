using CoinBucket.Modules.Kyc.Domain.Limits;

namespace CoinBucket.Modules.Kyc.Application.Abstractions;

public enum LimitConsumeStatus
{
    Consumed = 0,

    /// <summary>The reference was already consumed; nothing changed (idempotent retry).</summary>
    AlreadyConsumed = 1,

    /// <summary>The atomic cap check rejected the amount; the whole consumption rolled back.</summary>
    LimitExceeded = 2,
}

/// <summary>Outcome of one atomic consumption. <see cref="LimitUsd"/> is set when a cap rejected it.</summary>
public sealed record LimitConsumeOutcome(
    LimitConsumeStatus Status,
    LimitPeriod? Period = null,
    decimal? LimitUsd = null
);

/// <summary>
/// Atomic rolling-usage store (KYC-003). Implementations must make the consumption idempotent by
/// <c>referenceId</c> and must never let usage exceed a non-null cap under concurrency.
/// </summary>
public interface ILimitUsageStore
{
    /// <summary>
    /// Records <paramref name="amountUsd"/> against the daily and monthly periods in one transaction.
    /// A null cap means unlimited; a zero cap is handled by the caller as Kyc.TierInsufficient.
    /// </summary>
    Task<LimitConsumeOutcome> ConsumeAsync(
        Guid userId,
        LimitOperation operation,
        decimal amountUsd,
        string referenceId,
        decimal? dailyLimit,
        decimal? monthlyLimit,
        DateTimeOffset now,
        CancellationToken cancellationToken = default
    );

    /// <summary>Gives the amount back for a reference; a missing or already-released reference is a no-op.</summary>
    Task ReleaseAsync(string referenceId, CancellationToken cancellationToken = default);
}
