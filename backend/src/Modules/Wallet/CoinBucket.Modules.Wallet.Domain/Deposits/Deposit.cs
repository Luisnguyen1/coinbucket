namespace CoinBucket.Modules.Wallet.Domain.Deposits;

public enum DepositStatus
{
    /// <summary>Seen on-chain, waiting for confirmations (reorg window, CUS-004).</summary>
    Pending = 0,

    /// <summary>Required confirmations reached; credit not yet posted to the ledger.</summary>
    Confirmed = 1,

    /// <summary>Available balance credited via ILedgerApi (idempotent by tx hash + output index).</summary>
    Credited = 2,
}

/// <summary>
/// One detected on-chain deposit (CUS-004). Uniquely identified by (txHash, outputIndex) so the
/// credit is applied exactly once no matter how often the detector re-observes the transaction.
/// </summary>
public sealed class Deposit
{
    public const int TxHashMaxLength = 128;

    // Required by EF Core.
    private Deposit() { }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string NetworkCode { get; private set; } = string.Empty;

    public string AssetCode { get; private set; } = string.Empty;

    /// <summary>Positive credit amount (decimal per ADR-0005).</summary>
    public decimal Amount { get; private set; }

    public string TxHash { get; private set; } = string.Empty;

    public int OutputIndex { get; private set; }

    public int Confirmations { get; private set; }

    public int RequiredConfirmations { get; private set; }

    public DepositStatus Status { get; private set; }

    public DateTimeOffset DetectedAt { get; private set; }

    public DateTimeOffset? CreditedAt { get; private set; }

    /// <summary>Ledger journal entry written by the credit (for support and reconciliation).</summary>
    public Guid? CreditedEntryId { get; private set; }

    public static Deposit Create(
        Guid id,
        Guid userId,
        string networkCode,
        string assetCode,
        decimal amount,
        string txHash,
        int outputIndex,
        int requiredConfirmations,
        DateTimeOffset detectedAt
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentException.ThrowIfNullOrWhiteSpace(txHash);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(txHash.Length, TxHashMaxLength);
        ArgumentOutOfRangeException.ThrowIfLessThan(requiredConfirmations, 1);

        return new Deposit
        {
            Id = id,
            UserId = userId,
            NetworkCode = Domain.Networks.Network.Normalize(networkCode),
            AssetCode = assetCode.Trim().ToUpperInvariant(),
            Amount = amount,
            TxHash = txHash.Trim(),
            OutputIndex = outputIndex,
            Confirmations = 0,
            RequiredConfirmations = requiredConfirmations,
            Status = DepositStatus.Pending,
            DetectedAt = detectedAt,
        };
    }

    /// <summary>
    /// One more block confirmed. When the required count is reached the deposit becomes Confirmed and
    /// is eligible for the ledger credit (CUS-004: credit only after required confirmations).
    /// </summary>
    public void RecordConfirmation()
    {
        if (Status != DepositStatus.Pending)
        {
            return;
        }

        Confirmations++;
        if (Confirmations >= RequiredConfirmations)
        {
            Status = DepositStatus.Confirmed;
        }
    }

    /// <summary>Confirmed → Credited after the ledger entry committed. Throws on any other status.</summary>
    public void MarkCredited(Guid entryId, DateTimeOffset creditedAt)
    {
        if (Status != DepositStatus.Confirmed)
        {
            throw new InvalidOperationException($"Deposit {Id} cannot be credited while {Status}.");
        }

        CreditedEntryId = entryId;
        CreditedAt = creditedAt;
        Status = DepositStatus.Credited;
    }
}
