using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Audit.Application.Abstractions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Application.AuditTrail;

public sealed record SearchAuditEntriesQuery(AuditEntryFilter Filter, int Page = 1, int PageSize = 50)
    : IQuery<PagedResult<AuditEntryDto>>;

internal sealed class SearchAuditEntriesValidator : AbstractValidator<SearchAuditEntriesQuery>
{
    public SearchAuditEntriesValidator()
    {
        RuleFor(q => q.Page).GreaterThanOrEqualTo(1);
        RuleFor(q => q.PageSize).InclusiveBetween(1, 200);
        RuleFor(q => q.Filter.ActionPrefix).MaximumLength(AuditTrailMax.ActionLength);
        RuleFor(q => q.Filter.SubjectType).MaximumLength(AuditTrailMax.SubjectTypeLength);
        RuleFor(q => q.Filter.From)
            .LessThanOrEqualTo(q => q.Filter.To)
            .When(q => q.Filter.From.HasValue && q.Filter.To.HasValue)
            .WithMessage("'from' must not be after 'to'.");
    }
}

internal static class AuditTrailMax
{
    public const int ActionLength = 128;
    public const int SubjectTypeLength = 64;
}

/// <summary>Admin audit search (AUD-001/AUD-002): filter by actor, subject, action prefix and time window.</summary>
internal sealed class SearchAuditEntriesHandler(IAuditDbContext db)
    : IQueryHandler<SearchAuditEntriesQuery, PagedResult<AuditEntryDto>>
{
    public async Task<Result<PagedResult<AuditEntryDto>>> Handle(
        SearchAuditEntriesQuery query,
        CancellationToken cancellationToken
    )
    {
        var entries = ApplyFilter(db.AuditEntries.AsNoTracking(), query.Filter);

        var total = await entries.CountAsync(cancellationToken);
        var items = await entries
            .OrderByDescending(e => e.Id)
            .Skip((query.Page - 1) * query.PageSize)
            .Take(query.PageSize)
            .Select(AuditEntryDto.Projection)
            .ToListAsync(cancellationToken);

        return new PagedResult<AuditEntryDto>(items, query.Page, query.PageSize, total);
    }

    internal static IQueryable<Domain.AuditTrail.AuditEntry> ApplyFilter(
        IQueryable<Domain.AuditTrail.AuditEntry> entries,
        AuditEntryFilter filter
    )
    {
        if (filter.ActorUserId is { } actor)
        {
            entries = entries.Where(e => e.ActorUserId == actor);
        }

        if (!string.IsNullOrWhiteSpace(filter.SubjectType))
        {
            var subjectType = filter.SubjectType.Trim();
            entries = entries.Where(e => e.SubjectType == subjectType);
        }

        if (filter.SubjectId is { } subject)
        {
            entries = entries.Where(e => e.SubjectId == subject);
        }

        if (!string.IsNullOrWhiteSpace(filter.ActionPrefix))
        {
            var prefix = filter.ActionPrefix.Trim();
            entries = entries.Where(e => e.Action.StartsWith(prefix));
        }

        if (filter.From is { } from)
        {
            entries = entries.Where(e => e.OccurredAt >= from);
        }

        if (filter.To is { } to)
        {
            entries = entries.Where(e => e.OccurredAt <= to);
        }

        return entries;
    }
}
