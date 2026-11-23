using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Notifications.Contracts;
using CoinBucket.Modules.Wallet.Application.Abstractions;
using CoinBucket.Modules.Wallet.Domain.Custody;
using CoinBucket.Modules.Wallet.Domain.Withdrawals;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Wallet.Application.Withdrawals;

/// <summary>
/// Broadcast &amp; tracking engine (CUS-007), driven by the leader-gated worker. Approved withdrawals
/// are broadcast through <see cref="ICustodyProvider"/> (→ Broadcasting); Broadcasting withdrawals are
/// polled, and on confirmation settled in the ledger — user Locked down by amount + fee, system
/// Custody up by the amount, the network fee booked to Fees — with idempotency key
/// <c>withdrawal:{id}:settle</c>. The user is notified on confirmation.
/// </summary>
public sealed partial class WithdrawalProcessor(
    IWalletDbContext db,
    ILedgerApi ledger,
    INotificationsApi notifications,
    ICustodyProvider custody,
    TimeProvider timeProvider,
    ILogger<WithdrawalProcessor> logger
)
{
    private const int BatchSize = 50;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await BroadcastPendingAsync(cancellationToken);
        await TrackBroadcastAsync(cancellationToken);
    }

    /// <summary>Approved → Broadcasting via the custody provider. A broadcast failure keeps the
    /// withdrawal Approved so the next tick retries it.</summary>
    private async Task BroadcastPendingAsync(CancellationToken cancellationToken)
    {
        var approved = await db
            .Withdrawals.Where(w => w.Status == WithdrawalStatus.Approved)
            .OrderBy(w => w.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var withdrawal in approved)
        {
            try
            {
                var txHash = await custody.BroadcastWithdrawalAsync(
                    withdrawal.Id,
                    withdrawal.NetworkCode,
                    withdrawal.AssetCode,
                    withdrawal.Amount,
                    withdrawal.Address,
                    withdrawal.Memo,
                    cancellationToken
                );
                withdrawal.MarkBroadcasting(txHash, timeProvider.GetUtcNow());
                await db.SaveChangesAsync(cancellationToken);
                LogBroadcast(logger, withdrawal.Id, txHash);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Leave Approved; retried on the next tick. Real providers fail transiently all the time.
                LogBroadcastFailed(logger, withdrawal.Id, ex);
                db.ClearTrackedChanges();
            }
        }
    }

    /// <summary>Broadcasting → Confirmed once the provider reports the transaction confirmed.</summary>
    private async Task TrackBroadcastAsync(CancellationToken cancellationToken)
    {
        var broadcasting = await db
            .Withdrawals.Where(w => w.Status == WithdrawalStatus.Broadcasting)
            .OrderBy(w => w.BroadcastAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        foreach (var withdrawal in broadcasting)
        {
            var status = await custody.GetTransactionStatusAsync(
                withdrawal.NetworkCode,
                withdrawal.TxHash!,
                cancellationToken
            );

            switch (status)
            {
                case CustodyTransactionStatus.Pending:
                    continue;
                case CustodyTransactionStatus.Failed:
                    // No failure path exists in simulation; a real provider triggers a reversal/refund
                    // flow (CUS-007 follow-up). Keep polling and surface it loudly.
                    LogProviderFailed(logger, withdrawal.Id);
                    continue;
                default:
                    break;
            }

            var settled = await ledger.PostAsync(
                new JournalEntryRequest(
                    ReferenceType: "Withdrawal",
                    ReferenceId: withdrawal.Id,
                    Postings:
                    [
                        new LedgerPostingRequest(
                            withdrawal.UserId,
                            LedgerAccountPurpose.Locked,
                            withdrawal.AssetCode,
                            -withdrawal.TotalDeduction
                        ),
                        new LedgerPostingRequest(
                            null,
                            LedgerAccountPurpose.Custody,
                            withdrawal.AssetCode,
                            withdrawal.Amount
                        ),
                        new LedgerPostingRequest(null, LedgerAccountPurpose.Fees, withdrawal.AssetCode, withdrawal.Fee),
                    ],
                    ActorType: LedgerActorType.System,
                    Memo: $"Withdrawal settle {withdrawal.TxHash} to {withdrawal.Address}",
                    IdempotencyKey: $"withdrawal:{withdrawal.Id}:settle"
                ),
                cancellationToken
            );
            if (settled.IsFailure)
            {
                LogSettleFailed(logger, withdrawal.Id, settled.Error.Code);
                db.ClearTrackedChanges();
                continue;
            }

            var now = timeProvider.GetUtcNow();
            withdrawal.MarkConfirmed(settled.Value.EntryId, now);
            db.CustodyMovements.Add(
                CustodyMovement.Create(
                    Guid.CreateVersion7(),
                    withdrawal.AssetCode,
                    -withdrawal.Amount,
                    CustodyMovementKind.WithdrawalSettle,
                    withdrawal.Id,
                    now
                )
            );
            await db.SaveChangesAsync(cancellationToken);

            await notifications.NotifyUserAsync(
                new UserNotificationRequest(
                    withdrawal.UserId,
                    Type: "wallet.withdrawal.confirmed",
                    Category: NotificationCategory.Account,
                    Title: "Withdrawal sent",
                    Body: $"Your {withdrawal.Amount:0.##########} {withdrawal.AssetCode} withdrawal on {withdrawal.NetworkCode} was broadcast and confirmed (tx {withdrawal.TxHash})."
                ),
                cancellationToken
            );
        }
    }
}

public sealed partial class WithdrawalProcessor
{
    [LoggerMessage(Level = LogLevel.Information, Message = "Withdrawal {WithdrawalId} broadcast as {TxHash}")]
    private static partial void LogBroadcast(ILogger logger, Guid withdrawalId, string txHash);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Broadcast of withdrawal {WithdrawalId} failed; retrying next tick"
    )]
    private static partial void LogBroadcastFailed(ILogger logger, Guid withdrawalId, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Custody provider reported withdrawal {WithdrawalId} as failed")]
    private static partial void LogProviderFailed(ILogger logger, Guid withdrawalId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Settle of withdrawal {WithdrawalId} failed ({ErrorCode}); retrying next tick"
    )]
    private static partial void LogSettleFailed(ILogger logger, Guid withdrawalId, string errorCode);
}
