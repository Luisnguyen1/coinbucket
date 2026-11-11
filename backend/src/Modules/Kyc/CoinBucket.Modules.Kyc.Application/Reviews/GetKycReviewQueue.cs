using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Kyc.Application.Abstractions;
using CoinBucket.Modules.Kyc.Domain.Profiles;
using CoinBucket.Modules.Kyc.Domain.Reviews;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Kyc.Application.Reviews;

public sealed record KycReviewDto(
    Guid Id,
    Guid UserId,
    int Tier,
    string Status,
    string? ProviderNote,
    DateTimeOffset CreatedAt,
    DateTimeOffset? DecidedAt,
    Guid? DecidedBy,
    string? DecisionNote
);

public sealed record GetKycReviewQueueQuery(string? Status, int Page = 1, int PageSize = 20)
    : IQuery<PagedResult<KycReviewDto>>;

internal sealed class GetKycReviewQueueValidator : AbstractValidator<GetKycReviewQueueQuery>
{
    public GetKycReviewQueueValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
        RuleFor(q => q.Status)
            .Must(s => s is null || s is "open" or "approved" or "rejected")
            .WithMessage("Status must be one of: open, approved, rejected.");
    }
}

/// <summary>The manual review queue (KYC-004): provider "review needed" outcomes waiting for a decision.</summary>
internal sealed class GetKycReviewQueueHandler(IKycDbContext db)
    : IQueryHandler<GetKycReviewQueueQuery, PagedResult<KycReviewDto>>
{
    public async Task<Result<PagedResult<KycReviewDto>>> Handle(
        GetKycReviewQueueQuery query,
        CancellationToken cancellationToken
    )
    {
        var reviews = db.KycReviews.AsNoTracking();

        if (query.Status is { } status)
        {
            reviews = reviews.Where(r => r.Status == ParseStatus(status));
        }

        var total = await reviews.CountAsync(cancellationToken);
        var items = await reviews
            .OrderByDescending(r => r.CreatedAt)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(r => new KycReviewDto(
                r.Id,
                r.UserId,
                r.Tier,
                r.Status.ToString().ToLowerInvariant(),
                r.ProviderNote,
                r.CreatedAt,
                r.DecidedAt,
                r.DecidedBy,
                r.DecisionNote
            ))
            .ToListAsync(cancellationToken);

        return new PagedResult<KycReviewDto>(items, query.Page, query.PageSize, total);
    }

    private static KycReviewStatus ParseStatus(string status) =>
        status.ToLowerInvariant() switch
        {
            "approved" => KycReviewStatus.Approved,
            "rejected" => KycReviewStatus.Rejected,
            _ => KycReviewStatus.Open,
        };
}
