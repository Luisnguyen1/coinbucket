using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Identity.Contracts;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Status;

/// <summary>One verification attempt as returned by GET /api/kyc/me (KYC-001).</summary>
public sealed record KycVerificationDto(
    Guid Id,
    KycTier TargetTier,
    KycVerificationState Status,
    IReadOnlyList<string> RejectLabels,
    string? ProviderComment,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    DateTimeOffset? ExpiresAt,
    string Provider
);

/// <summary>
/// The user's KYC state (KYC-001). The first fields keep the pre-refactor profile contract working for
/// the current frontend; the later fields are the KYC-001 shape used by new clients.
/// </summary>
public sealed record KycMeDto(
    Guid UserId,
    int Tier,
    string Status,
    string? ProviderReference,
    DateTimeOffset? SubmittedAt,
    DateTimeOffset? DecidedAt,
    string? RejectionReason,
    DateTimeOffset? RecheckDueAt,
    KycTier CurrentTier,
    bool EmailVerified,
    DateTimeOffset? TierExpiresAt,
    KycTier? NextTier,
    bool CanStartVerification,
    bool ReverificationRequired,
    IReadOnlyList<KycVerificationDto> Verifications
);

public sealed record GetMyKycStatusQuery(Guid UserId) : IQuery<KycMeDto>;

internal sealed class GetMyKycStatusHandler(IKycDbContext db, IIdentityApi identityApi, TimeProvider timeProvider)
    : IQueryHandler<GetMyKycStatusQuery, KycMeDto>
{
    public async Task<Result<KycMeDto>> Handle(GetMyKycStatusQuery query, CancellationToken cancellationToken)
    {
        var applicant = await db.Applicants.SingleOrDefaultAsync(a => a.UserId == query.UserId, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (applicant is null)
        {
            // Accounts created before the Kyc module existed get their applicant lazily on first read.
            applicant = KycApplicant.Create(query.UserId, now);
            db.Applicants.Add(applicant);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A concurrent request created it first; use that row.
                db.Applicants.Remove(applicant);
                applicant = await db.Applicants.SingleAsync(a => a.UserId == query.UserId, cancellationToken);
            }
        }

        // Self-heal: legacy verified users may have missed the UserEmailVerifiedIntegrationEvent.
        if (!applicant.EmailVerified && await identityApi.IsEmailConfirmedAsync(query.UserId, cancellationToken))
        {
            var mark = applicant.MarkEmailVerified(now);
            if (mark.IsSuccess)
            {
                await db.SaveChangesAsync(cancellationToken);
            }
        }

        var verifications = await db
            .Verifications.AsNoTracking()
            .Where(v => v.ApplicantId == applicant.Id)
            .OrderByDescending(v => v.CreatedAt)
            .Select(v => new KycVerificationDto(
                v.Id,
                v.TargetTier.ToContract(),
                v.Status.ToContract(),
                v.RejectLabels,
                v.ProviderComment,
                v.SubmittedAt,
                v.DecidedAt,
                v.ExpiresAt,
                v.Provider
            ))
            .ToListAsync(cancellationToken);

        var latest = verifications.FirstOrDefault();
        var nextTier = NextTier(applicant.CurrentTier);
        var hasActiveForNext = verifications.Any(v => v.TargetTier == nextTier?.ToContract() && IsActive(v.Status));
        var reverificationRequired =
            applicant.CurrentTier != Tier.Tier0
            && applicant.TierExpiresAt is { } expiresAt
            && expiresAt <= now.AddDays(30);
        var canStartCurrentTierReverification =
            reverificationRequired
            && !verifications.Any(v => v.TargetTier == applicant.CurrentTier.ToContract() && IsActive(v.Status));

        return new KycMeDto(
            applicant.UserId,
            (int)applicant.CurrentTier,
            latest?.Status.ToWireForm() ?? "none",
            applicant.ProviderApplicantId,
            latest?.SubmittedAt,
            latest?.DecidedAt,
            latest?.ProviderComment,
            applicant.TierExpiresAt,
            applicant.CurrentTier.ToContract(),
            applicant.EmailVerified,
            applicant.TierExpiresAt,
            nextTier?.ToContract(),
            (nextTier is not null && applicant.EnsureTierPrerequisite(nextTier.Value).IsSuccess && !hasActiveForNext)
                || canStartCurrentTierReverification,
            reverificationRequired,
            verifications
        );
    }

    private static Tier? NextTier(Tier current) =>
        current switch
        {
            Tier.Tier0 => Tier.Tier1,
            Tier.Tier1 => Tier.Tier2,
            _ => null,
        };

    private static bool IsActive(KycVerificationState status) =>
        status
            is KycVerificationState.Initiated
                or KycVerificationState.Pending
                or KycVerificationState.InReview
                or KycVerificationState.ResubmissionRequested;
}
