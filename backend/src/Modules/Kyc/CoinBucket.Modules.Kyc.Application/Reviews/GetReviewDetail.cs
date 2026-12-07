using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

public sealed record ReviewNoteDto(Guid Id, Guid AuthorId, string Note, DateTimeOffset CreatedAt);

/// <summary>Latest provider verdict shown next to the queue item (metadata only, never documents).</summary>
public sealed record ProviderReviewDto(
    string ReviewStatus,
    string? ReviewAnswer,
    IReadOnlyList<string> RejectLabels,
    string? ClientComment,
    DateTimeOffset? DocumentValidUntil
);

/// <summary>Everything a reviewer needs to decide one verification (KYC-004).</summary>
public sealed record ReviewDetailDto(
    Guid VerificationId,
    Guid UserId,
    KycTier TargetTier,
    KycVerificationState Status,
    DateTimeOffset? SubmittedAt,
    Guid? AssignedReviewerId,
    IReadOnlyList<string> RejectLabels,
    string? ProviderComment,
    KycTier ApplicantTier,
    bool EmailVerified,
    DateTimeOffset? TierExpiresAt,
    IReadOnlyList<ReviewNoteDto> Notes,
    ProviderReviewDto? ProviderReview,
    string? ProviderDashboardUrl
);

public sealed record GetReviewDetailQuery(Guid VerificationId) : IQuery<ReviewDetailDto>;

internal sealed class GetReviewDetailHandler(
    IKycDbContext db,
    IKycProvider provider,
    KycReviewOptions options
) : IQueryHandler<GetReviewDetailQuery, ReviewDetailDto>
{
    public async Task<Result<ReviewDetailDto>> Handle(
        GetReviewDetailQuery query,
        CancellationToken cancellationToken
    )
    {
        var verification = await db.Verifications.AsNoTracking()
            .SingleOrDefaultAsync(v => v.Id == query.VerificationId, cancellationToken);
        if (verification is null)
        {
            return KycErrors.VerificationNotFound;
        }

        var applicant = await db.Applicants.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Id == verification.ApplicantId, cancellationToken);

        var notes = await db
            .ReviewNotes.AsNoTracking()
            .Where(n => n.VerificationId == verification.Id)
            .OrderBy(n => n.CreatedAt)
            .Select(n => new ReviewNoteDto(n.Id, n.AuthorId, n.Note, n.CreatedAt))
            .ToListAsync(cancellationToken);

        ProviderReviewDto? providerReview = null;
        if (!string.IsNullOrWhiteSpace(applicant?.ProviderApplicantId))
        {
            var fetched = await provider.GetApplicantReviewAsync(applicant.ProviderApplicantId, cancellationToken);
            if (fetched.IsSuccess)
            {
                var review = fetched.Value;
                providerReview = new ProviderReviewDto(
                    review.ReviewStatus.ToString(),
                    review.ReviewAnswer,
                    review.RejectLabels,
                    review.ClientComment,
                    review.DocumentValidUntil
                );
            }
        }

        var dashboardUrl =
            applicant?.ProviderApplicantId is { Length: > 0 } providerApplicantId
            && verification.Provider.Equals("sumsub", StringComparison.OrdinalIgnoreCase)
            && !string.IsNullOrWhiteSpace(options.DashboardApplicantUrlTemplate)
                ? string.Format(options.DashboardApplicantUrlTemplate, providerApplicantId)
                : null;

        return new ReviewDetailDto(
            verification.Id,
            verification.UserId,
            verification.TargetTier.ToContract(),
            verification.Status.ToContract(),
            verification.SubmittedAt,
            verification.AssignedReviewerId,
            verification.RejectLabels,
            verification.ProviderComment,
            (applicant?.CurrentTier ?? Tier.Tier0).ToContract(),
            applicant?.EmailVerified ?? false,
            applicant?.TierExpiresAt,
            notes,
            providerReview,
            dashboardUrl
        );
    }
}
