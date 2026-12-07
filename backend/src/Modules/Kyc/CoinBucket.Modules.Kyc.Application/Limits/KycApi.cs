using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Limits;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Limits;

/// <summary>In-process API for other modules (KYC-001/003): tier read plus limit check/consume/release.</summary>
internal sealed class KycApi(IKycDbContext db, IKycLimitService limits) : IKycApi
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

    public Task<Result> CheckLimitAsync(
        Guid userId,
        KycLimitOperation operation,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    ) => limits.CheckAsync(userId, operation.ToDomain(), amountUsd, cancellationToken);

    public Task<Result> ConsumeLimitAsync(
        Guid userId,
        KycLimitOperation operation,
        decimal amountUsd,
        string referenceId,
        CancellationToken cancellationToken = default
    ) => limits.ConsumeAsync(userId, operation.ToDomain(), amountUsd, referenceId, cancellationToken);

    public Task ReleaseLimitAsync(string referenceId, CancellationToken cancellationToken = default) =>
        limits.ReleaseAsync(referenceId, cancellationToken);

    public Task<IReadOnlyList<KycLimitUsageDto>> GetLimitsAsync(
        Guid userId,
        CancellationToken cancellationToken = default
    ) => limits.GetUsageAsync(userId, cancellationToken);

    public async Task<KycLimitCheckResult> CheckLimitsAsync(
        Guid userId,
        string action,
        decimal amountUsd,
        CancellationToken cancellationToken = default
    )
    {
        var operation = KycLimitEvaluator.ParseOperation(action);
        if (operation is null)
        {
            return new KycLimitCheckResult(false, 0, null, KycErrors.InvalidAction.Code);
        }

        var evaluation = await limits.EvaluateAsync(userId, operation.Value, amountUsd, cancellationToken);
        return new KycLimitCheckResult(
            evaluation.Allowed,
            (int)evaluation.EffectiveTier,
            evaluation.RemainingUsd,
            evaluation.Error?.Code
        );
    }
}
