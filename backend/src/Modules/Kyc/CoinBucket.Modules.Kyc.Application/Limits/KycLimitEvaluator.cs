using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>Result of a cap evaluation (pure domain logic; unit-tested without EF).</summary>
public sealed record LimitEvaluation(bool Allowed, Tier EffectiveTier, decimal? RemainingUsd, Error? Error)
{
    public static LimitEvaluation Deny(Tier tier, Error error) => new(false, tier, null, error);
}

/// <summary>
/// Pure cap check (KYC-003): the requested USD-equivalent amount against the caps configured for the
/// user's effective tier. The applicant's tier is only raised after an approved verification, so the
/// caller passes the current granted tier. Until the Ledger module tracks rolling usage, the amount
/// itself is compared with the daily and monthly caps; later waves pass usage in and reuse this evaluator.
/// </summary>
public static class KycLimitEvaluator
{
    public static LimitEvaluation Evaluate(
        Tier effectiveTier,
        KycLimitAction action,
        decimal amountUsd,
        IReadOnlyDictionary<(Tier Tier, KycLimitAction Action, KycLimitPeriod Period), decimal> limits
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amountUsd);

        if (!limits.TryGetValue((effectiveTier, action, KycLimitPeriod.Daily), out var dailyLimit))
        {
            // No configured cap = unrestricted for that tier/action.
            return new LimitEvaluation(true, effectiveTier, null, null);
        }

        if (amountUsd > dailyLimit)
        {
            return LimitEvaluation.Deny(effectiveTier, KycErrors.LimitExceeded(amountUsd, dailyLimit, "daily"));
        }

        // With no usage tracking yet, a monthly cap stricter than the daily one also gates the single amount.
        if (
            limits.TryGetValue((effectiveTier, action, KycLimitPeriod.Monthly), out var monthlyLimit)
            && amountUsd > monthlyLimit
        )
        {
            return LimitEvaluation.Deny(effectiveTier, KycErrors.LimitExceeded(amountUsd, monthlyLimit, "monthly"));
        }

        return new LimitEvaluation(true, effectiveTier, dailyLimit - amountUsd, null);
    }

    public static KycLimitAction? ParseAction(string? action) =>
        (action ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "trade" => KycLimitAction.Trade,
            "deposit" => KycLimitAction.Deposit,
            "withdraw" => KycLimitAction.Withdraw,
            _ => null,
        };
}
