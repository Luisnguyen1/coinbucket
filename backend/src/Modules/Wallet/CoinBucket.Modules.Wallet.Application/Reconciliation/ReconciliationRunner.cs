using System.Diagnostics;
using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Contracts;
using CoinBucket.Modules.Wallet.Domain.Reconciliation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Wallet.Application.Reconciliation;

/// <summary>
/// On-chain vs ledger reconciliation (RCN-001), leader-gated and hourly. Per asset: the simulated
/// custody provider's tracked holdings (custody_movements — the stand-in for the provider's balance
/// API) against the ledger expectation (credited deposits − settled withdrawals). Any drift is
/// CRITICAL-logged and published as <see cref="WalletReconciliationDriftedIntegrationEvent"/>.
///
/// Follow-up for the Ledger owner: once ILedgerApi can read system account balances
/// (GetSystemAccountBalanceAsync), the ledger side should read the actual Custody account instead of
/// the operations-derived expectation; today no such cross-module read exists.
/// </summary>
public sealed partial class ReconciliationRunner(
    IWalletDbContext db,
    IEventBus eventBus,
    TimeProvider timeProvider,
    ILogger<ReconciliationRunner> logger
)
{
    public async Task<ReconciliationReportDto> RunAsync(CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();

        var custodyBalances = await db
            .CustodyMovements.AsNoTracking()
            .GroupBy(m => m.AssetCode)
            .Select(g => new { AssetCode = g.Key, Balance = g.Sum(m => m.Amount) })
            .ToDictionaryAsync(x => x.AssetCode, x => x.Balance, cancellationToken);

        var creditedDeposits = await db
            .Deposits.AsNoTracking()
            .Where(d => d.Status == Domain.Deposits.DepositStatus.Credited)
            .GroupBy(d => d.AssetCode)
            .Select(g => new { AssetCode = g.Key, Total = g.Sum(d => d.Amount) })
            .ToDictionaryAsync(x => x.AssetCode, x => x.Total, cancellationToken);

        var settledWithdrawals = await db
            .Withdrawals.AsNoTracking()
            .Where(w => w.Status == Domain.Withdrawals.WithdrawalStatus.Confirmed)
            .GroupBy(w => w.AssetCode)
            .Select(g => new { AssetCode = g.Key, Total = g.Sum(w => w.Amount) })
            .ToDictionaryAsync(x => x.AssetCode, x => x.Total, cancellationToken);

        stopwatch.Stop();
        var checkedAt = timeProvider.GetUtcNow();
        var durationMs = (int)stopwatch.ElapsedMilliseconds;

        var assetCodes = custodyBalances
            .Keys.Union(creditedDeposits.Keys)
            .Union(settledWithdrawals.Keys)
            .OrderBy(code => code)
            .ToList();

        var items = new List<ReconciliationItemDto>();
        foreach (var assetCode in assetCodes)
        {
            var custody = custodyBalances.GetValueOrDefault(assetCode);
            var ledgerExpected =
                creditedDeposits.GetValueOrDefault(assetCode) - settledWithdrawals.GetValueOrDefault(assetCode);

            var check = ReconciliationCheck.Create(
                Guid.CreateVersion7(),
                checkedAt,
                assetCode,
                custody,
                ledgerExpected,
                durationMs
            );
            db.ReconciliationChecks.Add(check);
            items.Add(
                new ReconciliationItemDto(
                    check.AssetCode,
                    check.CustodyBalance,
                    check.LedgerBalance,
                    check.Drift,
                    check.Healthy
                )
            );

            if (!check.Healthy)
            {
                LogDrift(logger, assetCode, check.CustodyBalance, check.LedgerBalance, check.Drift);
                await eventBus.PublishAsync(
                    new WalletReconciliationDriftedIntegrationEvent(
                        Guid.CreateVersion7(),
                        checkedAt,
                        check.AssetCode,
                        check.CustodyBalance,
                        check.LedgerBalance,
                        check.Drift,
                        checkedAt
                    ),
                    cancellationToken
                );
            }
        }

        if (assetCodes.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return new ReconciliationReportDto(checkedAt, items.All(i => i.Healthy), durationMs, items);
    }
}

public sealed partial class ReconciliationRunner
{
    [LoggerMessage(
        Level = LogLevel.Critical,
        Message = "Reconciliation drift on {AssetCode}: custody {CustodyBalance} vs ledger {LedgerBalance} (drift {Drift})"
    )]
    private static partial void LogDrift(
        ILogger logger,
        string assetCode,
        decimal custodyBalance,
        decimal ledgerBalance,
        decimal drift
    );
}
