using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>Result of a cap evaluation (pure logic; unit-tested without EF).</summary>
public sealed record LimitEvaluation(bool Allowed, Tier EffectiveTier, decimal? RemainingUsd, Error? Error)
{
    public static LimitEvaluation Deny(Tier tier, Error error) => new(false, tier, null, error);
}

/// <summary>
/// Pure cap check (KYC-003): the requested USD-equivalent amount against a tier's daily and monthly caps
/// and the usage already accumulated in each period. Null caps mean unlimited; a zero cap blocks the
/// operation with Kyc.TierInsufficient.
/// </summary>
public static class KycLimitEvaluator
{
    public static LimitEvaluation Evaluate(
        Tier tier,
        LimitOperation operation,
        decimal amountUsd,
        decimal? dailyLimit,
        decimal? monthlyLimit,
        decimal dailyUsed,
        decimal monthlyUsed
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(amountUsd);

        if (dailyLimit == 0m || monthlyLimit == 0m)
        {
            return LimitEvaluation.Deny(tier, KycErrors.TierInsufficient);
        }

        if (dailyLimit is { } dailyRemainingCap)
        {
            var remaining = dailyRemainingCap - dailyUsed;
            if (amountUsd > remaining)
            {
                return LimitEvaluation.Deny(tier, KycErrors.LimitExceeded(remaining, operation.ToString(), "daily"));
            }
        }

        if (monthlyLimit is { } monthlyRemainingCap)
        {
            var remaining = monthlyRemainingCap - monthlyUsed;
            if (amountUsd > remaining)
            {
                return LimitEvaluation.Deny(tier, KycErrors.LimitExceeded(remaining, operation.ToString(), "monthly"));
            }
        }

        var dailyRoom = dailyLimit is { } d ? d - dailyUsed : (decimal?)null;
        var monthlyRoom = monthlyLimit is { } m ? m - monthlyUsed : (decimal?)null;
        var room = Min(dailyRoom, monthlyRoom);

        return new LimitEvaluation(true, tier, room, null);
    }

    /// <summary>Case-insensitive parser for the admin/legacy wire names ("trade" | "deposit" | "withdraw").</summary>
    public static LimitOperation? ParseOperation(string? operation) =>
        (operation ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "trade" => LimitOperation.Trade,
            "deposit" => LimitOperation.Deposit,
            "withdraw" or "withdrawal" => LimitOperation.Withdrawal,
            _ => null,
        };

    public static LimitPeriod? ParsePeriod(string? period) =>
        (period ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "daily" => LimitPeriod.Daily,
            "monthly" => LimitPeriod.Monthly,
            _ => null,
        };

    private static decimal? Min(decimal? a, decimal? b) =>
        (a, b) switch
        {
            (null, null) => null,
            (null, _) => b,
            (_, null) => a,
            _ => decimal.Min(a!.Value, b!.Value),
        };
}
