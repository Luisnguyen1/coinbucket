using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain.Reconciliation;
using Microsoft.EntityFrameworkCore;

namespace CoinBucket.Modules.Wallet.Application.Reconciliation;

public sealed record GetReconciliationQuery : IQuery<ReconciliationReportDto?>;

/// <summary>The latest reconciliation run (RCN-001) for the ops dashboard; null before the first run.</summary>
internal sealed class GetReconciliationHandler(IWalletDbContext db)
    : IQueryHandler<GetReconciliationQuery, ReconciliationReportDto?>
{
    public async Task<Result<ReconciliationReportDto?>> Handle(
        GetReconciliationQuery query,
        CancellationToken cancellationToken
    )
    {
        var lastCheckedAt = await db
            .ReconciliationChecks.AsNoTracking()
            .OrderByDescending(c => c.CheckedAt)
            .Select(c => (DateTimeOffset?)c.CheckedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (lastCheckedAt is null)
        {
            return Result.Success<ReconciliationReportDto?>(null);
        }

        var items = await db
            .ReconciliationChecks.AsNoTracking()
            .Where(c => c.CheckedAt == lastCheckedAt.Value)
            .OrderBy(c => c.AssetCode)
            .ToListAsync(cancellationToken);

        return Result.Success<ReconciliationReportDto?>(
            new ReconciliationReportDto(
                lastCheckedAt.Value,
                items.All(i => i.Healthy),
                items.Count == 0 ? 0 : items.Max(i => i.DurationMs),
                [
                    .. items.Select(i => new ReconciliationItemDto(
                        i.AssetCode,
                        i.CustodyBalance,
                        i.LedgerBalance,
                        i.Drift,
                        i.Healthy
                    )),
                ]
            )
        );
    }
}
