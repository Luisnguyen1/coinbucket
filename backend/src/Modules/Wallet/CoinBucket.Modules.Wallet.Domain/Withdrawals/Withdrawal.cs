namespace CoinBucket.Modules.Wallet.Domain.Withdrawals;

/// <summary>
/// Withdrawal lifecycle (CUS-005/006/007). Funds are locked at creation; two distinct admins must
/// approve withdrawals at or above the risk threshold; broadcasting happens on final approval; the
/// settle leg moves the locked amount out once the broadcast confirms.
/// </summary>
public enum WithdrawalStatus
{
    /// <summary>Created and funds locked; waiting for the first approval (2-approval risk band).</summary>
    PendingReview = 0,

    /// <summary>First admin approved; waiting for the second, distinct admin.</summary>
    AwaitingSecondApproval = 1,

    /// <summary>Fully approved (both admins, or auto-approved below the risk threshold); ready to broadcast.</summary>
    Approved = 2,

    /// <summary>Broadcast by the custody provider; waiting for on-chain confirmation.</summary>
    Broadcasting = 3,

    /// <summary>Confirmed on-chain and settled in the ledger (terminal).</summary>
    Confirmed = 4,

    /// <summary>Rejected by an admin; locked funds returned to Available (terminal).</summary>
    Rejected = 5,
}

/// <summary>
/// A user withdrawal request (CUS-005). The requested amount and the network fee are locked together
/// at creation; on settle the fee goes to the system Fees account and the amount to Custody.
/// Rejection unlocks everything. Amounts are <c>decimal</c> per ADR-0005.
/// </summary>
public sealed class Withdrawal
{
    public const int AddressMaxLength = 128;
    public const int MemoMaxLength = 64;
    public const int TxHashMaxLength = 128;
    public const int RejectionReasonMaxLength = 512;

    // Required by EF Core.
    private Withdrawal() { }

    public Guid Id { get; private set; }

    public Guid UserId { get; private set; }

    public string NetworkCode { get; private set; } = string.Empty;

    public string AssetCode { get; private set; } = string.Empty;

    /// <summary>The amount the user asked to withdraw (the fee is charged on top of this).</summary>
    public decimal Amount { get; private set; }

    /// <summary>Network fee locked together with <see cref="Amount"/> at request time.</summary>
    public decimal Fee { get; private set; }

    public string Address { get; private set; } = string.Empty;

    public string? Memo { get; private set; }

    /// <summary>USD-equivalent of <see cref="Amount"/> at request time — drives the risk banding.</summary>
    public decimal AmountUsd { get; private set; }

    /// <summary>1 (auto-approved below threshold) or 2 (multi-approval band).</summary>
    public int RequiredApprovals { get; private set; }

    public WithdrawalStatus Status { get; private set; }

    public Guid? FirstApprovedBy { get; private set; }

    public DateTimeOffset? FirstApprovedAt { get; private set; }

    public Guid? SecondApprovedBy { get; private set; }

    public DateTimeOffset? SecondApprovedAt { get; private set; }

    public Guid? RejectedBy { get; private set; }

    public DateTimeOffset? RejectedAt { get; private set; }

    public string? RejectionReason { get; private set; }

    public string? TxHash { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? BroadcastAt { get; private set; }

    public DateTimeOffset? ConfirmedAt { get; private set; }

    /// <summary>Ledger journal entry of the settle leg.</summary>
    public Guid? SettledEntryId { get; private set; }

    public static Withdrawal Create(
        Guid id,
        Guid userId,
        string networkCode,
        string assetCode,
        decimal amount,
        decimal fee,
        string address,
        string? memo,
        decimal amountUsd,
        int requiredApprovals,
        DateTimeOffset createdAt
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(amount);
        ArgumentOutOfRangeException.ThrowIfNegative(fee);
        ArgumentOutOfRangeException.ThrowIfNegative(amountUsd);
        ArgumentOutOfRangeException.ThrowIfLessThan(requiredApprovals, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(requiredApprovals, 2);
        ArgumentException.ThrowIfNullOrWhiteSpace(address);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(address.Length, AddressMaxLength);
        var normalizedMemo = memo?.Trim();
        if (normalizedMemo?.Length == 0)
        {
            normalizedMemo = null;
        }

        if (normalizedMemo is not null)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThan(normalizedMemo.Length, MemoMaxLength);
        }

        return new Withdrawal
        {
            Id = id,
            UserId = userId,
            NetworkCode = Domain.Networks.Network.Normalize(networkCode),
            AssetCode = assetCode.Trim().ToUpperInvariant(),
            Amount = amount,
            Fee = fee,
            Address = address.Trim(),
            Memo = normalizedMemo,
            AmountUsd = amountUsd,
            RequiredApprovals = requiredApprovals,
            Status = requiredApprovals == 1 ? WithdrawalStatus.Approved : WithdrawalStatus.PendingReview,
            CreatedAt = createdAt,
        };
    }

    /// <summary>Total deduction locked in the ledger: amount + network fee.</summary>
    public decimal TotalDeduction => Amount + Fee;

    /// <summary>True while an admin decision can still be recorded (CUS-006 review queue states).</summary>
    public bool IsAwaitingDecision =>
        Status is WithdrawalStatus.PendingReview or WithdrawalStatus.AwaitingSecondApproval;

    /// <summary>Two DISTINCT admins: the second approver must differ from the first.</summary>
    public bool CanBeApprovedBy(Guid adminId) => FirstApprovedBy != adminId;

    /// <summary>
    /// Records one approval. First approval (2-approval band) moves PendingReview →
    /// AwaitingSecondApproval; the final approval moves it to Approved (ready to broadcast).
    /// Throws when the withdrawal is not awaiting a decision or the same admin approves twice.
    /// </summary>
    public void Approve(Guid adminId, DateTimeOffset approvedAt)
    {
        if (!IsAwaitingDecision)
        {
            throw new InvalidOperationException($"Withdrawal {Id} cannot be approved while {Status}.");
        }

        if (FirstApprovedBy == adminId)
        {
            throw new InvalidOperationException(
                $"Withdrawal {Id} requires approvals from two distinct administrators."
            );
        }

        if (FirstApprovedBy is null)
        {
            FirstApprovedBy = adminId;
            FirstApprovedAt = approvedAt;
            Status = WithdrawalStatus.AwaitingSecondApproval;
            return;
        }

        SecondApprovedBy = adminId;
        SecondApprovedAt = approvedAt;
        Status = WithdrawalStatus.Approved;
    }

    /// <summary>PendingReview/AwaitingSecondApproval → Rejected with a reason. The caller unlocks the funds.</summary>
    public void Reject(Guid adminId, DateTimeOffset rejectedAt, string reason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reason.Length, RejectionReasonMaxLength);
        if (!IsAwaitingDecision)
        {
            throw new InvalidOperationException($"Withdrawal {Id} cannot be rejected while {Status}.");
        }

        RejectedBy = adminId;
        RejectedAt = rejectedAt;
        RejectionReason = reason.Trim();
        Status = WithdrawalStatus.Rejected;
    }

    /// <summary>Approved → Broadcasting with the custody provider's transaction hash.</summary>
    public void MarkBroadcasting(string txHash, DateTimeOffset broadcastAt)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(txHash);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(txHash.Length, TxHashMaxLength);
        if (Status != WithdrawalStatus.Approved)
        {
            throw new InvalidOperationException($"Withdrawal {Id} cannot be broadcast while {Status}.");
        }

        TxHash = txHash.Trim();
        BroadcastAt = broadcastAt;
        Status = WithdrawalStatus.Broadcasting;
    }

    /// <summary>Broadcasting → Confirmed after the on-chain confirmation; the settle leg is the caller's job.</summary>
    public void MarkConfirmed(Guid settledEntryId, DateTimeOffset confirmedAt)
    {
        if (Status != WithdrawalStatus.Broadcasting)
        {
            throw new InvalidOperationException($"Withdrawal {Id} cannot be confirmed while {Status}.");
        }

        SettledEntryId = settledEntryId;
        ConfirmedAt = confirmedAt;
        Status = WithdrawalStatus.Confirmed;
    }
}
