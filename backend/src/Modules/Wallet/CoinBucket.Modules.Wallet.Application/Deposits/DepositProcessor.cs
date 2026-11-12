using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Notifications.Contracts;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain.Custody;
using CoinBucket.Modules.Wallet.Domain.Deposits;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Wallet.Application.Deposits;

/// <summary>
/// Deposit confirmation engine (CUS-004), driven by the leader-gated worker. Two phases per tick:
/// (1) simulated incoming transactions for a small random set of addressed users, exactly like a
/// custody-provider webhook stream would, and (2) one confirmation per pending deposit, crediting the
/// ledger at the required count. The credit is idempotent via the key <c>deposit:{txHash}:{outputIndex}</c>.
/// </summary>
public sealed partial class DepositProcessor(
    IWalletDbContext db,
    ILedgerApi ledger,
    INotificationsApi notifications,
    TimeProvider timeProvider,
    ILogger<DepositProcessor> logger
)
{
    /// <summary>
    /// Phase 1: invents incoming transactions (random asset on a deposit-enabled network, random
    /// amount, random tx hash) for up to <paramref name="maxDeposits"/> randomly chosen addresses.
    /// </summary>
    public async Task GenerateSimulatedIncomingAsync(
        DepositSimulationSettings settings,
        CancellationToken cancellationToken
    )
    {
        if (settings.MaxDepositsPerPoll <= 0)
        {
            return;
        }

        var candidates = await db
            .DepositAddresses.AsNoTracking()
            .Select(a => new { a.UserId, a.NetworkCode })
            .ToListAsync(cancellationToken);
        if (candidates.Count == 0)
        {
            return;
        }

        var enabledAssets = await db
            .AssetNetworks.AsNoTracking()
            .Where(an => an.DepositEnabled)
            .Join(
                db.Networks.AsNoTracking().Where(n => n.IsActive && n.DepositEnabled),
                an => an.NetworkCode,
                n => n.Code,
                (an, n) =>
                    new
                    {
                        an.NetworkCode,
                        an.AssetCode,
                        n.ConfirmationsRequired,
                    }
            )
            .ToListAsync(cancellationToken);
        if (enabledAssets.Count == 0)
        {
            return;
        }

        var picks = candidates.OrderBy(_ => Guid.NewGuid()).Take(settings.MaxDepositsPerPoll);
        foreach (var pick in picks)
        {
            var options = enabledAssets.Where(a => a.NetworkCode == pick.NetworkCode).ToList();
            if (options.Count == 0)
            {
                continue;
            }

            var asset = options[Random.Shared.Next(options.Count)];
            var amount = decimal.Round(
                settings.MinAmount
                    + (decimal)(Random.Shared.NextDouble() * (double)(settings.MaxAmount - settings.MinAmount)),
                8
            );

            var deposit = Deposit.Create(
                Guid.CreateVersion7(),
                pick.UserId,
                pick.NetworkCode,
                asset.AssetCode,
                amount,
                SimulateDepositHandler.GenerateTxHash(),
                outputIndex: 0,
                asset.ConfirmationsRequired,
                timeProvider.GetUtcNow()
            );
            db.Deposits.Add(deposit);
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>
    /// Phase 2: one confirmation per pending deposit; at the required count the deposit is credited —
    /// user Available up, system Custody down — and the user notified (DepositReceived). Idempotent:
    /// a crash between ledger post and row update replays the entry instead of double-crediting.
    /// </summary>
    public async Task ProcessConfirmationsAsync(CancellationToken cancellationToken)
    {
        var pending = await db
            .Deposits.Where(d => d.Status == DepositStatus.Pending || d.Status == DepositStatus.Confirmed)
            .OrderBy(d => d.DetectedAt)
            .Take(100)
            .ToListAsync(cancellationToken);

        foreach (var deposit in pending)
        {
            if (deposit.Status == DepositStatus.Pending)
            {
                deposit.RecordConfirmation();
            }

            if (deposit.Status != DepositStatus.Confirmed)
            {
                continue;
            }

            var posted = await ledger.PostAsync(
                new JournalEntryRequest(
                    ReferenceType: "Deposit",
                    ReferenceId: deposit.Id,
                    Postings:
                    [
                        new LedgerPostingRequest(
                            deposit.UserId,
                            LedgerAccountPurpose.Available,
                            deposit.AssetCode,
                            deposit.Amount
                        ),
                        new LedgerPostingRequest(
                            null,
                            LedgerAccountPurpose.Custody,
                            deposit.AssetCode,
                            -deposit.Amount
                        ),
                    ],
                    ActorType: LedgerActorType.System,
                    Memo: $"Deposit {deposit.TxHash}:{deposit.OutputIndex} on {deposit.NetworkCode}",
                    IdempotencyKey: $"deposit:{deposit.TxHash}:{deposit.OutputIndex}"
                ),
                cancellationToken
            );
            if (posted.IsFailure)
            {
                LogCreditFailed(logger, deposit.Id, posted.Error.Code);
                db.ClearTrackedChanges();
                return;
            }

            var now = timeProvider.GetUtcNow();
            deposit.MarkCredited(posted.Value.EntryId, now);
            db.CustodyMovements.Add(
                CustodyMovement.Create(
                    Guid.CreateVersion7(),
                    deposit.AssetCode,
                    deposit.Amount,
                    CustodyMovementKind.DepositSettle,
                    deposit.Id,
                    now
                )
            );
            await db.SaveChangesAsync(cancellationToken);

            await notifications.NotifyUserAsync(
                new UserNotificationRequest(
                    deposit.UserId,
                    Type: "wallet.deposit.received",
                    Category: NotificationCategory.Account,
                    Title: "Deposit credited",
                    Body: $"Your {deposit.Amount:0.##########} {deposit.AssetCode} deposit on {deposit.NetworkCode} was credited after {deposit.RequiredConfirmations} confirmations."
                ),
                cancellationToken
            );
        }

        // Persist the confirmation bumps of deposits that stayed Pending.
        await db.SaveChangesAsync(cancellationToken);
    }
}

public sealed partial class DepositProcessor
{
    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Credit for deposit {DepositId} failed ({ErrorCode}); will retry next tick"
    )]
    private static partial void LogCreditFailed(ILogger logger, Guid depositId, string errorCode);
}
