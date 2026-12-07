using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain.Verifications;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

/// <summary>One manual-review queue row (KYC-004).</summary>
public sealed record ReviewQueueItemDto(
    Guid VerificationId,
    Guid UserId,
    KycTier TargetTier,
    KycVerificationState Status,
    DateTimeOffset? SubmittedAt,
    int WaitingMinutes,
    Guid? AssignedReviewerId,
    IReadOnlyList<string> RejectLabels
);

/// <summary>
/// The reviewer queue (KYC-004): verifications the provider put on hold, oldest submission first. When
/// <see cref="AssignedToMe"/> is set only items claimed by <see cref="ReviewerId"/> are returned.
/// </summary>
public sealed record GetReviewQueueQuery(
    string? Status,
    bool AssignedToMe,
    Guid? ReviewerId,
    int Page,
    int PageSize
) : IQuery<PagedResult<ReviewQueueItemDto>>;

internal sealed class GetReviewQueueValidator : AbstractValidator<GetReviewQueueQuery>
{
    public GetReviewQueueValidator()
    {
        RuleFor(q => q.Page).GreaterThan(0);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
        RuleFor(q => q.ReviewerId)
            .NotEmpty()
            .When(q => q.AssignedToMe)
            .WithMessage("A reviewer id is required when filtering to my assignments.");
    }
}

internal sealed class GetReviewQueueHandler(IKycDbContext db, TimeProvider timeProvider)
    : IQueryHandler<GetReviewQueueQuery, PagedResult<ReviewQueueItemDto>>
{
    public async Task<Result<PagedResult<ReviewQueueItemDto>>> Handle(
        GetReviewQueueQuery query,
        CancellationToken cancellationToken
    )
    {
        var status = ParseStatus(query.Status);
        var now = timeProvider.GetUtcNow();

        var source = db
            .Verifications.AsNoTracking()
            .Where(v => v.Status == status);

        if (query.AssignedToMe)
        {
            var reviewerId = query.ReviewerId ?? Guid.Empty;
            source = source.Where(v => v.AssignedReviewerId == reviewerId);
        }

        var totalCount = await source.CountAsync(cancellationToken);
        var rows = await source
            .OrderBy(v => v.SubmittedAt ?? v.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(v => new
            {
                v.Id,
                v.UserId,
                v.TargetTier,
                v.Status,
                v.SubmittedAt,
                v.CreatedAt,
                v.AssignedReviewerId,
                v.RejectLabels,
            })
            .ToListAsync(cancellationToken);

        var items = rows
            .Select(row =>
            {
                var submittedAt = row.SubmittedAt ?? row.CreatedAt;
                return new ReviewQueueItemDto(
                    row.Id,
                    row.UserId,
                    row.TargetTier.ToContract(),
                    row.Status.ToContract(),
                    row.SubmittedAt,
                    Math.Max(0, (int)(now - submittedAt).TotalMinutes),
                    row.AssignedReviewerId,
                    row.RejectLabels
                );
            })
            .ToList();

        return new PagedResult<ReviewQueueItemDto>(items, query.Page, query.PageSize, totalCount);
    }

    private static VerificationStatus ParseStatus(string? status) =>
        Enum.TryParse<VerificationStatus>(status, ignoreCase: true, out var parsed)
        && parsed is VerificationStatus.Pending or VerificationStatus.InReview or VerificationStatus.ResubmissionRequested
            ? parsed
            : VerificationStatus.InReview;
}
