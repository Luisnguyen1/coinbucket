namespace CoinBucket.Modules.Wallet.Domain.Custody;

public enum CustodyMovementKind
{
    /// <summary>Deposit confirmed on-chain and credited: custody holdings up.</summary>
    DepositSettle = 0,

    /// <summary>Withdrawal confirmed on-chain: custody holdings down by the amount (the network fee is
    /// collected by the exchange in the simulated model, so it does not leave custody).</summary>
    WithdrawalSettle = 1,
}

/// <summary>
/// The simulated custody provider's own record of on-chain movements (RCN-001). Written next to — but
/// independently of — the ledger postings, so the reconciliation job compares two separately kept
/// books instead of one book against itself. With a real provider this is replaced by the provider's
/// balance API.
/// </summary>
public sealed class CustodyMovement
{
    // Required by EF Core.
    private CustodyMovement() { }

    public Guid Id { get; private set; }

    public string AssetCode { get; private set; } = string.Empty;

    /// <summary>Signed: positive for incoming deposits, negative for outgoing withdrawals.</summary>
    public decimal Amount { get; private set; }

    public CustodyMovementKind Kind { get; private set; }

    /// <summary>Deposit id or withdrawal id the movement belongs to.</summary>
    public Guid ReferenceId { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    public static CustodyMovement Create(
        Guid id,
        string assetCode,
        decimal amount,
        CustodyMovementKind kind,
        Guid referenceId,
        DateTimeOffset occurredAt
    )
    {
        ArgumentOutOfRangeException.ThrowIfZero(amount);

        return new CustodyMovement
        {
            Id = id,
            AssetCode = assetCode.Trim().ToUpperInvariant(),
            Amount = amount,
            Kind = kind,
            ReferenceId = referenceId,
            OccurredAt = occurredAt,
        };
    }
}
