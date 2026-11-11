using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Ledger.Domain.Accounts;
using CoinBucket.Modules.Ledger.Domain.Entries;

namespace CoinBucket.Modules.Ledger.Application.Abstractions;

/// <summary>One planned posting leg, addressing the account by (owner, purpose, asset).</summary>
/// <param name="Amount">Signed: positive credits the account, negative debits it.</param>
public sealed record PostingLeg(Guid? OwnerUserId, AccountPurpose Purpose, string AssetCode, decimal Amount);

/// <summary>
/// The transactional core of the double-entry ledger (LED-001/002). Implemented in Infrastructure with
/// SELECT ... FOR UPDATE row locks; callers get balanced, idempotent, precision-checked postings.
/// </summary>
public interface ILedgerPostingService
{
    /// <summary>
    /// Posts a journal entry: resolves (creating when missing) the referenced accounts, row-locks them,
    /// validates sufficiency and precision, then commits the immutable entry and the balance projection
    /// in ONE transaction. Idempotent by <paramref name="idempotencyKey"/> (replays return the original
    /// entry with <c>Replayed = true</c>).
    /// </summary>
    Task<Result<LedgerOperationResult>> PostAsync(
        string referenceType,
        Guid referenceId,
        EntryActorType actorType,
        Guid? actorUserId,
        IReadOnlyList<PostingLeg> legs,
        string? memo,
        string? idempotencyKey,
        CancellationToken cancellationToken
    );

    /// <summary>Lock funds for an operation (LED-002): Available → Locked, idempotent by (userId, asset, referenceId).</summary>
    Task<Result<LedgerOperationResult>> LockAsync(
        Guid userId,
        string assetCode,
        decimal amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken
    );

    /// <summary>Release locked funds back to Available. Null amount = everything locked for the reference.</summary>
    Task<Result<LedgerOperationResult>> UnlockAsync(
        Guid userId,
        string assetCode,
        decimal? amount,
        string referenceType,
        Guid referenceId,
        CancellationToken cancellationToken
    );
}
