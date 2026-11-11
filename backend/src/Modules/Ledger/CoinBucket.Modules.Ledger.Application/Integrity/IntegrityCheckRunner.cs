using System.Diagnostics;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Application.Abstractions;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Ledger.Domain.Integrity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Ledger.Application.Integrity;

/// <summary>Drift of one asset when SUM(postings) != SUM(account balances).</summary>
public sealed record AssetIntegrityDrift(string AssetCode, decimal PostingSum, decimal BalanceSum, decimal Drift);

/// <summary>The last integrity-check outcome, as shown by GET /api/ledger/admin/integrity.</summary>
public sealed record IntegrityCheckDto(
    Guid Id,
    DateTimeOffset CheckedAt,
    bool Healthy,
    int AssetsChecked,
    string? DriftJson,
    int DurationMs
);

public sealed record GetIntegrityQuery() : IQuery<IntegrityCheckDto?>;

internal sealed class GetIntegrityHandler(ILedgerDbContext db) : IQueryHandler<GetIntegrityQuery, IntegrityCheckDto?>
{
    public async Task<Result<IntegrityCheckDto?>> Handle(GetIntegrityQuery query, CancellationToken cancellationToken)
    {
        var last = await db
            .IntegrityChecks.AsNoTracking()
            .OrderByDescending(c => c.CheckedAt)
            .ThenByDescending(c => c.Id)
            .Select(c => new IntegrityCheckDto(
                c.Id,
                c.CheckedAt,
                c.Healthy,
                c.AssetsChecked,
                c.DriftJson,
                c.DurationMs
            ))
            .FirstOrDefaultAsync(cancellationToken);

        return last;
    }
}

/// <summary>
/// Ledger integrity verification (LED-005): per asset, SUM(postings) must equal SUM(account balances).
/// Every run writes an <see cref="IntegrityCheckResult"/> row; drift additionally raises a CRITICAL
/// log and publishes <see cref="LedgerIntegrityDriftedIntegrationEvent"/> per affected asset.
/// Invoked hourly by the leader-gated worker; tests invoke it directly.
/// </summary>
public sealed partial class IntegrityCheckRunner(
    ILedgerDbContext db,
    IEventBus eventBus,
    TimeProvider timeProvider,
    ILogger<IntegrityCheckRunner> logger
)
{
    private static readonly JsonSerializerOptions DriftJsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<IntegrityCheckDto> RunAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        var postingSums = await db
            .Postings.AsNoTracking()
            .GroupBy(p => p.AssetCode)
            .Select(g => new { AssetCode = g.Key, Sum = g.Sum(p => p.Amount) })
            .ToDictionaryAsync(x => x.AssetCode, x => x.Sum, StringComparer.Ordinal, cancellationToken);

        var balanceSums = await db
            .Accounts.AsNoTracking()
            .GroupBy(a => a.AssetCode)
            .Select(g => new { AssetCode = g.Key, Sum = g.Sum(a => a.Balance) })
            .ToDictionaryAsync(x => x.AssetCode, x => x.Sum, StringComparer.Ordinal, cancellationToken);

        var drifted = new List<AssetIntegrityDrift>();
        foreach (
            var assetCode in postingSums
                .Keys.Union(balanceSums.Keys, StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
        )
        {
            var postingSum = postingSums.GetValueOrDefault(assetCode);
            var balanceSum = balanceSums.GetValueOrDefault(assetCode);
            if (postingSum != balanceSum)
            {
                drifted.Add(new AssetIntegrityDrift(assetCode, postingSum, balanceSum, postingSum - balanceSum));
            }
        }

        stopwatch.Stop();
        var checkedAt = timeProvider.GetUtcNow();
        var driftJson = drifted.Count > 0 ? JsonSerializer.Serialize(drifted, DriftJsonOptions) : null;
        var result = IntegrityCheckResult.Create(
            Guid.CreateVersion7(),
            checkedAt,
            healthy: drifted.Count == 0,
            assetsChecked: balanceSums.Count,
            driftJson,
            (int)stopwatch.ElapsedMilliseconds
        );
        db.IntegrityChecks.Add(result);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var drift in drifted)
        {
            LogDrift(logger, drift.AssetCode, drift.PostingSum, drift.BalanceSum, drift.Drift);
            await eventBus.PublishAsync(
                new LedgerIntegrityDriftedIntegrationEvent(
                    Guid.CreateVersion7(),
                    checkedAt,
                    drift.AssetCode,
                    drift.PostingSum,
                    drift.BalanceSum,
                    drift.Drift,
                    checkedAt
                ),
                cancellationToken
            );
        }

        LogCompleted(logger, result.AssetsChecked, result.Healthy, result.DurationMs);
        return new IntegrityCheckDto(
            result.Id,
            result.CheckedAt,
            result.Healthy,
            result.AssetsChecked,
            result.DriftJson,
            result.DurationMs
        );
    }

    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "Ledger integrity drift on {AssetCode}: postings sum {PostingSum} != balances sum {BalanceSum} (drift {Drift})"
    )]
    private static partial void LogDrift(
        ILogger logger,
        string assetCode,
        decimal postingSum,
        decimal balanceSum,
        decimal drift
    );

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Ledger integrity check completed: {AssetsChecked} assets, healthy {Healthy}, {DurationMs} ms"
    )]
    private static partial void LogCompleted(ILogger logger, int assetsChecked, bool healthy, int durationMs);
}
