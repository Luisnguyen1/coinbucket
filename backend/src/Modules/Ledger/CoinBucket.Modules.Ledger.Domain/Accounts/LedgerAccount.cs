namespace CoinBucket.Modules.Ledger.Domain.Accounts;

/// <summary>Purpose an account serves — mirrors <c>LedgerAccountPurpose</c> in Ledger.Contracts.</summary>
public enum AccountPurpose
{
    Available = 0,

    Locked = 1,

    Fees = 2,

    Revenue = 3,

    Custody = 4,

    Adjustment = 5,
}

/// <summary>
/// One account of the double-entry ledger, unique per (owner, purpose, asset) (LED-001). The account
/// rows ARE the balances projection (LED-002): <see cref="Balance"/> is updated in the same transaction
/// as the postings that caused it, guarded by a database CHECK (balance &gt;= 0) plus
/// <see cref="Debit"/>'s own guard. System accounts have a null owner (fees, revenue, custody,
/// adjustment).
/// </summary>
public sealed class LedgerAccount
{
    // Required by EF Core.
    private LedgerAccount() { }

    public Guid Id { get; private set; }

    /// <summary>Owning user; null = system account (fees/revenue/custody/adjustment).</summary>
    public Guid? OwnerUserId { get; private set; }

    public string AssetCode { get; private set; } = string.Empty;

    public AccountPurpose Purpose { get; private set; }

    /// <summary>Current balance; never negative. Updated only through <see cref="Credit"/>/<see cref="Debit"/>.</summary>
    public decimal Balance { get; private set; }

    public static LedgerAccount Create(Guid id, Guid? ownerUserId, string assetCode, AccountPurpose purpose) =>
        new()
        {
            Id = id,
            OwnerUserId = ownerUserId,
            AssetCode = Assets.Asset.Normalize(assetCode),
            Purpose = purpose,
            Balance = 0m,
        };

    /// <summary>
    /// Adds <paramref name="amount"/> (must be positive) to the balance. Rounding is the caller's
    /// responsibility (<see cref="Money.Money"/>); amounts already match the asset's precision here.
    /// </summary>
    public void Credit(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount, 0m);
        Balance += amount;
    }

    /// <summary>
    /// Subtracts <paramref name="amount"/> (must be positive) from the balance. Throws when funds are
    /// insufficient — callers check first and return <see cref="LedgerErrors.InsufficientFunds"/>;
    /// the DB CHECK constraint is the final backstop.
    /// </summary>
    public void Debit(decimal amount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(amount, 0m);
        if (Balance < amount)
        {
            throw new InvalidOperationException(
                $"Insufficient funds on account {Id}: balance {Balance}, debit {amount}."
            );
        }

        Balance -= amount;
    }

    /// <summary>
    /// Applies a signed delta in one step. User accounts may never go negative (guarded here and by
    /// the DB CHECK); system contra accounts (owner null, e.g. Adjustment) legitimately run negative
    /// when funding user credits, matching standard exchange bookkeeping.
    /// </summary>
    public void ApplyDelta(decimal delta)
    {
        if (OwnerUserId is not null && Balance + delta < 0m)
        {
            throw new InvalidOperationException(
                $"Insufficient funds on account {Id}: balance {Balance}, delta {delta}."
            );
        }

        Balance += delta;
    }
}
