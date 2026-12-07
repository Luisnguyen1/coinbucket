using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Application.Status;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

/// <summary>KYC state shown on the admin user detail page (KYC-004); the email comes from ADM-002.</summary>
public sealed record UserKycSummaryDto(
    Guid UserId,
    KycTier Tier,
    bool EmailVerified,
    DateTimeOffset? TierExpiresAt,
    IReadOnlyList<KycVerificationDto> Verifications
);

public sealed record GetUserKycSummaryQuery(Guid UserId) : IQuery<UserKycSummaryDto>;

internal sealed class GetUserKycSummaryHandler(IKycDbContext db)
    : IQueryHandler<GetUserKycSummaryQuery, UserKycSummaryDto>
{
    public async Task<Result<UserKycSummaryDto>> Handle(
        GetUserKycSummaryQuery query,
        CancellationToken cancellationToken
    )
    {
        var applicant = await db.Applicants.AsNoTracking()
            .SingleOrDefaultAsync(a => a.UserId == query.UserId, cancellationToken);
        if (applicant is null)
        {
            return KycErrors.ApplicantNotFound;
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

        return new UserKycSummaryDto(
            applicant.UserId,
            applicant.CurrentTier.ToContract(),
            applicant.EmailVerified,
            applicant.TierExpiresAt,
            verifications
        );
    }
}
