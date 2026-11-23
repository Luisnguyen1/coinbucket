using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Audit.Application.Abstractions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Audit.Application.AuditTrail;

/// <summary>Upper bound on rows a single CSV export materializes; compliance archives should not exceed this.</summary>
public static class AuditExportMax
{
    public const int Rows = 50_000;
}

public sealed record ExportAuditEntriesQuery(AuditEntryFilter Filter, int MaxRows = 10_000)
    : IQuery<IReadOnlyList<AuditEntryDto>>;

internal sealed class ExportAuditEntriesValidator : AbstractValidator<ExportAuditEntriesQuery>
{
    public ExportAuditEntriesValidator()
    {
        RuleFor(q => q.MaxRows).InclusiveBetween(1, AuditExportMax.Rows);
    }
}

/// <summary>
/// Loads entries for the compliance CSV export (AUD-002), newest first, capped at
/// <see cref="ExportAuditEntriesQuery.MaxRows"/>. The endpoint owns CSV formatting/escaping.
/// </summary>
internal sealed class ExportAuditEntriesHandler(IAuditDbContext db)
    : IQueryHandler<ExportAuditEntriesQuery, IReadOnlyList<AuditEntryDto>>
{
    public async Task<Result<IReadOnlyList<AuditEntryDto>>> Handle(
        ExportAuditEntriesQuery query,
        CancellationToken cancellationToken
    )
    {
        var entries = SearchAuditEntriesHandler.ApplyFilter(db.AuditEntries.AsNoTracking(), query.Filter);

        var items = await entries
            .OrderByDescending(e => e.Id)
            .Take(query.MaxRows)
            .Select(AuditEntryDto.Projection)
            .ToListAsync(cancellationToken);

        return items;
    }
}
