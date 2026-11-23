using CoinBucket.Modules.Ledger.Domain.Accounts;

namespace CoinBucket.Modules.Ledger.Domain.Entries;

/// <summary>Who or what caused the entry — mirrors <c>LedgerActorType</c> in Ledger.Contracts.</summary>
public enum EntryActorType
{
    User = 0,

    Admin = 1,

    System = 2,
}

/// <summary>One signed leg of a journal entry. Immutable once written; corrections are reversing entries.</summary>
public sealed class Posting
{
    public const int NoteMaxLength = 512;

    // Required by EF Core.
    private Posting() { }

    public Guid Id { get; private set; }

    public Guid JournalEntryId { get; private set; }

    public Guid AccountId { get; private set; }

    /// <summary>Signed amount: positive = credit, negative = debit. Never zero (DB CHECK backstop).</summary>
    public decimal Amount { get; private set; }

    /// <summary>Denormalized asset code so the zero-sum trigger can group without joining.</summary>
    public string AssetCode { get; private set; } = string.Empty;

    public static Posting Create(Guid id, Guid journalEntryId, Guid accountId, decimal amount, string assetCode)
    {
        ArgumentOutOfRangeException.ThrowIfZero(amount);

        return new Posting
        {
            Id = id,
            JournalEntryId = journalEntryId,
            AccountId = accountId,
            Amount = amount,
            AssetCode = Assets.Asset.Normalize(assetCode),
        };
    }
}

/// <summary>
/// One double-entry transaction (LED-001): at least two <see cref="Posting"/>s whose sum is ZERO for
/// every asset. Immutable (DB trigger rejects UPDATE/DELETE); corrections are reversals created with
/// <see cref="CreateReversal"/>. Carries a business reference and an optional unique idempotency key.
/// </summary>
public sealed class JournalEntry
{
    public const int ReferenceTypeMaxLength = 32;
    public const int IdempotencyKeyMaxLength = 128;
    public const int MemoMaxLength = 512;

    private readonly List<Posting> _postings = [];

    // Required by EF Core.
    private JournalEntry() { }

    public Guid Id { get; private set; }

    /// <summary>Business operation kind: Trade, Settlement, Lock, Unlock, Adjustment, Deposit, Withdrawal, Reversal, ...</summary>
    public string ReferenceType { get; private set; } = string.Empty;

    /// <summary>Id of the business operation (order id, trade id, adjustment id, ...).</summary>
    public Guid ReferenceId { get; private set; }

    /// <summary>Unique when set; a second entry with the same key is rejected/replayed (ADR-0005 idempotency).</summary>
    public string? IdempotencyKey { get; private set; }

    public string? Memo { get; private set; }

    public EntryActorType ActorType { get; private set; }

    public Guid? ActorUserId { get; private set; }

    /// <summary>Stored UTC; ids are Guid v7 so ordering by Id equals insertion order.</summary>
    public DateTimeOffset OccurredAt { get; private set; }

    public IReadOnlyList<Posting> Postings => _postings.AsReadOnly();

    /// <summary>
    /// Creates a balanced entry. Validates the ledger invariant: at least two postings, all amounts
    /// non-zero, and per-asset sums equal to zero. Callers must have verified sufficient funds already;
    /// balance mutation happens on the resolved accounts.
    /// </summary>
    /// <param name="postings">Spec is (accountId, amount, assetCode) — accounts resolved by the caller.</param>
    public static JournalEntry Create(
        Guid id,
        DateTimeOffset occurredAt,
        string referenceType,
        Guid referenceId,
        EntryActorType actorType,
        Guid? actorUserId,
        IReadOnlyList<(Guid AccountId, decimal Amount, string AssetCode)> postings,
        string? memo = null,
        string? idempotencyKey = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(referenceType);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(referenceType.Length, ReferenceTypeMaxLength);
        if (idempotencyKey is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(idempotencyKey);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(idempotencyKey.Length, IdempotencyKeyMaxLength);
        }

        if (memo is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(memo.Length, MemoMaxLength);
        }

        var entry = new JournalEntry
        {
            Id = id,
            OccurredAt = occurredAt,
            ReferenceType = referenceType.Trim().ToUpperInvariant(),
            ReferenceId = referenceId,
            ActorType = actorType,
            ActorUserId = actorUserId,
            Memo = string.IsNullOrWhiteSpace(memo) ? null : memo.Trim(),
            IdempotencyKey = idempotencyKey,
        };

        foreach (var (accountId, amount, assetCode) in postings)
        {
            entry._postings.Add(Posting.Create(Guid.CreateVersion7(), id, accountId, amount, assetCode));
        }

        ValidateInvariants(entry);
        return entry;
    }

    /// <summary>
    /// Domain service for corrections (LED-001): builds a reversal that cancels <paramref name="original"/>
    /// exactly — every posting negated, same asset grouping, reference type "Reversal", memo linking
    /// back. Because negation is exact, reversal + original sums to zero to the last decimal.
    /// </summary>
    public static JournalEntry CreateReversal(
        JournalEntry original,
        DateTimeOffset occurredAt,
        EntryActorType actorType,
        Guid? actorUserId,
        string reason,
        string? idempotencyKey = null
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);

        return Create(
            Guid.CreateVersion7(),
            occurredAt,
            "Reversal",
            original.Id,
            actorType,
            actorUserId,
            original._postings.Select(p => (p.AccountId, -p.Amount, p.AssetCode)).ToList(),
            $"Reversal of entry {original.Id}: {reason.Trim()}",
            idempotencyKey
        );
    }

    /// <summary>The ledger invariant, in one place for tests: ≥ 2 postings, no zero amounts, per-asset sums zero.</summary>
    public static void ValidateInvariants(JournalEntry entry)
    {
        if (entry._postings.Count < 2)
        {
            throw new InvalidOperationException(LedgerErrors.TooFewPostings.Description);
        }

        var sumsPerAsset = new Dictionary<string, decimal>(StringComparer.Ordinal);
        foreach (var posting in entry._postings)
        {
            if (posting.Amount == 0m)
            {
                throw new InvalidOperationException(LedgerErrors.ZeroAmountPosting.Description);
            }

            sumsPerAsset[posting.AssetCode] = sumsPerAsset.GetValueOrDefault(posting.AssetCode) + posting.Amount;
        }

        foreach (var (asset, sum) in sumsPerAsset)
        {
            if (sum != 0m)
            {
                throw new InvalidOperationException(
                    $"{LedgerErrors.UnbalancedEntry.Description} Asset {asset} sums to {sum}."
                );
            }
        }
    }
}
