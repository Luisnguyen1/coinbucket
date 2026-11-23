using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Profiles;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>In-process read API for other modules (KYC-001/003): tier read plus the limits check.</summary>
internal sealed class KycApi(IKycDbContext db) : IKycApi
{
    public async Task<KycTierDto?> GetUserTierAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var profile = await db
            .KycProfiles.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.Tier, p.Status })
            .SingleOrDefaultAsync(cancellationToken);

        return profile is null ? null : new KycTierDto((int)profile.Tier, profile.Status.ToWireForm());
    }

    public async Task<KycLimitCheckResult> CheckLimitsAsync(
        Guid userId,
        string action,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    )
    {
        var parsedAction = KycLimitEvaluator.ParseAction(action);
        if (parsedAction is null)
        {
            return new KycLimitCheckResult(false, 0, null, KycErrors.InvalidAction.Code);
        }

        var profile = await db
            .KycProfiles.AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => new { p.Tier, p.Status })
            .SingleOrDefaultAsync(cancellationToken);

        var limits = await db
            .KycLimits.AsNoTracking()
            .Select(l => new
            {
                l.Tier,
                l.Action,
                l.Period,
                l.LimitUsd,
            })
            .ToListAsync(cancellationToken);

        var caps = limits.ToDictionary(l => (l.Tier, l.Action, l.Period), l => l.LimitUsd);

        var evaluation = KycLimitEvaluator.Evaluate(
            profile?.Status ?? KycStatus.None,
            profile?.Tier ?? KycTier.Tier0,
            parsedAction.Value,
            amountUsd,
            caps
        );

        return new KycLimitCheckResult(
            evaluation.Allowed,
            (int)evaluation.EffectiveTier,
            evaluation.RemainingUsd,
            evaluation.Error?.Code
        );
    }
}
