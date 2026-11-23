using CoinBucket.Modules.Ledger.Domain.Assets;

namespace CoinBucket.Modules.Ledger.Domain.Adjustments;

public enum AdjustmentStatus
{
    Pending = 0,

    Approved = 1,

    Rejected = 2,

    Applied = 3,

    Failed = 4,
}

/// <summary>
/// Maker-checker manual balance adjustment (LED-004): a staff member proposes a signed credit/debit;
/// a DIFFERENT staff member approves or rejects; approval applies one balanced journal entry between
/// the system Adjustment account and the user's Available account. A debit larger than the user's
/// balance marks the adjustment Failed instead of applying it.
/// </summary>
public sealed class Adjustment
{
    public const int ReasonMaxLength = 512;
    public const int TicketRefMaxLength = 64;
    public const int FailureReasonMaxLength = 512;

    // Required by EF Core.
    private Adjustment() { }

    public Guid Id { get; private set; }

    public Guid TargetUserId { get; private set; }

    public string AssetCode { get; private set; } = string.Empty;

    /// <summary>Signed: positive credits the user, negative debits them.</summary>
    public decimal Amount { get; private set; }

    public string Reason { get; private set; } = string.Empty;

    /// <summary>Support-ticket or incident reference linking the adjustment to its authorization.</summary>
    public string TicketRef { get; private set; } = string.Empty;

    public Guid CreatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public AdjustmentStatus Status { get; private set; }

    public Guid? DecidedBy { get; private set; }

    public DateTimeOffset? DecidedAt { get; private set; }

    /// <summary>Journal entry written when the approved adjustment was applied.</summary>
    public Guid? AppliedEntryId { get; private set; }

    public string? FailureReason { get; private set; }

    public static Adjustment Create(
        Guid id,
        Guid targetUserId,
        string assetCode,
        decimal amount,
        string reason,
        string ticketRef,
        Guid createdBy,
        DateTimeOffset createdAt
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reason);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(reason.Length, ReasonMaxLength);
        ArgumentException.ThrowIfNullOrWhiteSpace(ticketRef);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(ticketRef.Length, TicketRefMaxLength);
        ArgumentOutOfRangeException.ThrowIfZero(amount);

        return new Adjustment
        {
            Id = id,
            TargetUserId = targetUserId,
            AssetCode = Asset.Normalize(assetCode),
            Amount = amount,
            Reason = reason.Trim(),
            TicketRef = ticketRef.Trim(),
            CreatedBy = createdBy,
            CreatedAt = createdAt,
            Status = AdjustmentStatus.Pending,
        };
    }

    /// <summary>Maker-checker: the decider must differ from <see cref="CreatedBy"/>.</summary>
    public bool CanBeDecidedBy(Guid deciderId) => deciderId != CreatedBy;

    /// <summary>Transitions Pending → Approved. Throws on any other current status.</summary>
    public void Approve(Guid decidedBy, DateTimeOffset decidedAt) =>
        Decide(AdjustmentStatus.Approved, decidedBy, decidedAt);

    /// <summary>Transitions Pending → Rejected. Throws on any other current status.</summary>
    public void Reject(Guid decidedBy, DateTimeOffset decidedAt) =>
        Decide(AdjustmentStatus.Rejected, decidedBy, decidedAt);

    private void Decide(AdjustmentStatus approvedOrRejected, Guid decidedBy, DateTimeOffset decidedAt)
    {
        EnsureStatus(AdjustmentStatus.Pending, "decided");
        Status = approvedOrRejected;
        DecidedBy = decidedBy;
        DecidedAt = decidedAt;
    }

    /// <summary>Transitions Approved → Applied after the journal entry committed.</summary>
    public void MarkApplied(Guid appliedEntryId)
    {
        EnsureStatus(AdjustmentStatus.Approved, "applied");
        AppliedEntryId = appliedEntryId;
        Status = AdjustmentStatus.Applied;
    }

    /// <summary>Transitions Approved → Failed with a reason (e.g. insufficient balance for a debit).</summary>
    public void MarkFailed(string failureReason)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failureReason);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(failureReason.Length, FailureReasonMaxLength);
        EnsureStatus(AdjustmentStatus.Approved, "applied");
        FailureReason = failureReason.Trim();
        Status = AdjustmentStatus.Failed;
    }

    private void EnsureStatus(AdjustmentStatus expected, string action)
    {
        if (Status != expected)
        {
            throw new InvalidOperationException($"Adjustment {Id} cannot be {action} while {Status}.");
        }
    }
}
