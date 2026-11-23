using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Domain;
using CoinBucket.Modules.Ledger.Domain.Adjustments;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Ledger.Application.Admin;

public sealed record GetAdjustmentsQuery(string? Status, int Page, int PageSize) : IQuery<PagedResult<AdjustmentDto>>;

internal sealed class GetAdjustmentsValidator : AbstractValidator<GetAdjustmentsQuery>
{
    public GetAdjustmentsValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 100);
        RuleFor(q => q.Status)
            .Must(s => s is null || AdjustmentDtoMapper.KnownStatuses.Contains(s.Trim().ToLowerInvariant()))
            .WithMessage("Status must be one of: pending, approved, rejected, applied, failed.");
    }
}

/// <summary>Lists adjustments for staff review, newest first, optionally filtered by status.</summary>
internal sealed class GetAdjustmentsHandler(ILedgerDbContext db)
    : IQueryHandler<GetAdjustmentsQuery, PagedResult<AdjustmentDto>>
{
    public async Task<Result<PagedResult<AdjustmentDto>>> Handle(
        GetAdjustmentsQuery query,
        CancellationToken cancellationToken
    )
    {
        var status = AdjustmentDtoMapper.ParseStatus(query.Status);
        var page = Math.Max(query.Page, 1);
        var pageSize = Math.Clamp(query.PageSize, 1, 100);

        var source = db.Adjustments.AsNoTracking();
        if (status is not null)
        {
            source = source.Where(a => a.Status == status);
        }

        var total = await source.CountAsync(cancellationToken);
        var items = await source
            .OrderByDescending(a => a.CreatedAt)
            .ThenBy(a => a.Id)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        return new PagedResult<AdjustmentDto>([.. items.Select(a => a.ToDto())], page, pageSize, total);
    }
}
