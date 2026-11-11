using CoinBucket.BuildingBlocks.Application.Events;
using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Ledger.Contracts;

/// <summary>Purpose an account serves. Accounts are unique per (owner, purpose, asset).</summary>
public enum LedgerAccountPurpose
{
    /// <summary>Spendable balance of a user (or system pool).</summary>
    Available = 0,

    /// <summary>Funds reserved by an in-flight operation (order lock, withdrawal).</summary>
    Locked = 1,

    /// <summary>Trading fees collected by the exchange (system only).</summary>
    Fees = 2,

    /// <summary>Exchange revenue (system only).</summary>
    Revenue = 3,

    /// <summary>Custody hot/cold wallet shadow accounts (system only).</summary>
    Custody = 4,

    /// <summary>Counter-account for manual admin adjustments (system only).</summary>
    Adjustment = 5,
}

/// <summary>Who or what caused a journal entry. Maps 1:1 to the audit actor vocabulary.</summary>
public enum LedgerActorType
{
    User = 0,

    Admin = 1,

    System = 2,
}

/// <summary>
/// One signed posting inside a <see cref="JournalEntryRequest"/>. Positive = credit, negative = debit.
/// Every journal entry must contain at least two postings and sum to zero per asset; the ledger rejects
/// anything else. Accounts are addressed by (owner, purpose, asset) — the ledger resolves or creates them.
/// </summary>
public sealed record LedgerPostingRequest(
    Guid? OwnerUserId,
    LedgerAccountPurpose Purpose,
    string AssetCode,
    decimal Amount
);

/// <summary>
/// Generic journal-entry write (LED-001). Callers that only need user balances should prefer
/// <see cref="ILedgerApi.LockFundsAsync"/>/<see cref="ILedgerApi.UnlockFundsAsync"/>; <c>PostAsync</c>
/// exists for settlement-style multi-leg flows (e.g. the matching engine writing a trade with fees).
/// </summary>
/// <param name="ReferenceType">Business operation kind: "Trade", "Settlement", "Lock", "Unlock", "Adjustment", "Deposit", "Withdrawal", "Reversal", ...</param>
/// <param name="ReferenceId">Business id of the operation (order id, trade id, ticket id, ...).</param>
/// <param name="IdempotencyKey">
/// Optional caller-supplied key. When set, a posting with the same key replays the original entry instead
/// of double-posting. Lock/unlock derive theirs automatically.
/// </param>
public sealed record JournalEntryRequest(
    string ReferenceType,
    Guid ReferenceId,
    IReadOnlyList<LedgerPostingRequest> Postings,
    LedgerActorType ActorType,
    Guid? ActorUserId = null,
    string? Memo = null,
    string? IdempotencyKey = null
);

/// <summary>
/// Outcome of a ledger write. <see cref="Replayed"/> is true when an idempotent replay occurred
/// (same idempotency key / reference already posted): nothing changed, the original entry is reported.
/// </summary>
public sealed record LedgerOperationResult(Guid EntryId, bool Replayed);

/// <summary>A user's balance per asset (LED-002). Amounts as <c>decimal</c> per ADR-0005.</summary>
public sealed record BalanceDto(string AssetCode, decimal Available, decimal Locked);

/// <summary>
/// In-process API of the double-entry ledger — the ONLY way other modules move or read money
/// (LED-001/002). Never query the ledger schema directly. Implementations are idempotent wherever
/// money moves and never throw for business failures.
/// </summary>
public interface ILedgerApi
{
    /// <summary>
    /// Posts a generic journal entry. Validates: ≥ 2 non-zero postings, sums to zero per asset,
    /// sufficient balance on every debited account. Balances update in the same transaction.
    /// </summary>
    Task<Result<LedgerOperationResult>> PostAsync(
        JournalEntryRequest request,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Moves <paramref name="amount"/> from the user's Available to their Locked account
    /// (one balanced entry, reference type "Lock"). Idempotent by (userId, asset, referenceId):
    /// a repeated call with the same reference returns the original entry (<c>Replayed = true</c>)
    /// and does NOT lock again. Fails with Ledger.InsufficientFunds when Available is too low.
    /// </summary>
    Task<Result<LedgerOperationResult>> LockFundsAsync(
        Guid userId,
        string assetCode,
        decimal amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Releases locked funds back to Available (reference type "Unlock"). <paramref name="amount"/>
    /// null/0 releases everything locked for (userId, asset, referenceId). Idempotent by
    /// (userId, asset, referenceId) like the lock. Fails with Ledger.InsufficientFunds when the
    /// locked balance is too low.
    /// </summary>
    Task<Result<LedgerOperationResult>> UnlockFundsAsync(
        Guid userId,
        string assetCode,
        decimal? amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken = default
    );

    /// <summary>Current available/locked balances for a user, one row per active asset (zeros included once accounts exist).</summary>
    Task<IReadOnlyList<BalanceDto>> GetBalancesAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Idempotently creates the user's Available + Locked accounts for every active asset.
    /// Call before the first balance touch (registration, first deposit) — lock/post also call it
    /// for the affected asset, so this is a convenience bulk warm-up.
    /// </summary>
    Task EnsureAccountsAsync(Guid userId, CancellationToken cancellationToken = default);
}

/// <summary>
/// Published by the integrity job (LED-005) when SUM(postings) != SUM(account balances) for any asset.
/// Critical: money has drifted; reconcile before touching the affected asset.
/// </summary>
public sealed record LedgerIntegrityDriftedIntegrationEvent(
    Guid Id,
    DateTimeOffset OccurredAt,
    string AssetCode,
    decimal PostingSum,
    decimal BalanceSum,
    decimal Drift,
    DateTimeOffset CheckedAt
) : IIntegrationEvent;
