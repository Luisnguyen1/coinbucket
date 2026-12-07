namespace CoinBucket.Modules.Kyc.Domain.Limits;

/// <summary>
/// One USD-equivalent cap per (tier, operation, period) — KYC-003. A null cap means unlimited; a cap of
/// zero blocks the operation for that tier entirely. Caps are editable at runtime through the admin API
/// without a deploy and are seeded with defaults by the AddTierLimits migration.
/// </summary>
public sealed class TierLimit
{
    // Required by EF Core.
    private TierLimit() { }

    public Applicants.Tier Tier { get; private set; }

    public LimitOperation Operation { get; private set; }

    public LimitPeriod Period { get; private set; }

    public decimal? MaxAmountUsd { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The admin who last changed the cap; null for seeded values.</summary>
    public Guid? UpdatedBy { get; private set; }

    public static TierLimit Create(
        Applicants.Tier tier,
        LimitOperation operation,
        LimitPeriod period,
        decimal? maxAmountUsd,
        DateTimeOffset now,
        Guid? updatedBy
    )
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxAmountUsd ?? 0m);

        return new TierLimit
        {
            Tier = tier,
            Operation = operation,
            Period = period,
            MaxAmountUsd = maxAmountUsd,
            UpdatedAt = now,
            UpdatedBy = updatedBy,
        };
    }

    public void Update(decimal? maxAmountUsd, DateTimeOffset now, Guid? updatedBy)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxAmountUsd ?? 0m);

        MaxAmountUsd = maxAmountUsd;
        UpdatedAt = now;
        UpdatedBy = updatedBy;
    }
}
