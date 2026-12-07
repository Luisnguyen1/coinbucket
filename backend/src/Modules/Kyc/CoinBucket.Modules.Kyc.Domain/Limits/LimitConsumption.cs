namespace CoinBucket.Modules.Kyc.Domain.Limits;

/// <summary>
/// One consumed limit amount, idempotent by <see cref="ReferenceId"/> (KYC-003). Trading and Wallet pass
/// their order/withdrawal id so a retried request never deducts twice. Releasing marks the row instead of
/// deleting it, keeping an auditable trace.
/// </summary>
public sealed class LimitConsumption
{
    public const int ReferenceIdMaxLength = 128;

    // Required by EF Core.
    private LimitConsumption() { }

    public string ReferenceId { get; private set; } = string.Empty;

    public Guid UserId { get; private set; }

    public LimitOperation Operation { get; private set; }

    public decimal AmountUsd { get; private set; }

    public DateTimeOffset ConsumedAt { get; private set; }

    public DateTimeOffset? ReleasedAt { get; private set; }
}
