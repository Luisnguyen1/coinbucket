using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>In-process read API for other modules (KYC-001/003): tier read plus the limits check.</summary>
internal sealed class KycApi(IKycDbContext db) : IKycApi
{
    public async Task<KycStatusDto?> GetStatusAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var applicant = await db
            .Applicants.AsNoTracking()
            .SingleOrDefaultAsync(a => a.UserId == userId, cancellationToken);
        if (applicant is null)
        {
            return null;
        }

        var latest = await db
            .Verifications.AsNoTracking()
            .Where(v => v.ApplicantId == applicant.Id)
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => new { v.TargetTier, v.Status })
            .FirstOrDefaultAsync(cancellationToken);

        var pending = await db
            .Verifications.AsNoTracking()
            .Where(v =>
                v.ApplicantId == applicant.Id
                && (
                    v.Status == VerificationStatus.Initiated
                    || v.Status == VerificationStatus.Pending
                    || v.Status == VerificationStatus.InReview
                    || v.Status == VerificationStatus.ResubmissionRequested
                )
            )
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => (Tier?)v.TargetTier)
            .FirstOrDefaultAsync(cancellationToken);

        return new KycStatusDto(
            applicant.UserId,
            applicant.CurrentTier.ToContract(),
            applicant.EmailVerified,
            latest?.Status.ToContract(),
            pending?.ToContract(),
            applicant.TierExpiresAt
        );
    }

    public async Task<KycTierDto?> GetUserTierAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var status = await GetStatusAsync(userId, cancellationToken);
        return status is null ? null : new KycTierDto((int)status.Tier, status.LatestStatus?.ToWireForm() ?? "none");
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

        var applicant = await db
            .Applicants.AsNoTracking()
            .Where(a => a.UserId == userId)
            .Select(a => new { a.CurrentTier })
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
            applicant?.CurrentTier ?? Tier.Tier0,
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
