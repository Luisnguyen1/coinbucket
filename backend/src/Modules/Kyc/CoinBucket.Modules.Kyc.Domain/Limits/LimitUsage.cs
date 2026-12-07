namespace CoinBucket.Modules.Kyc.Domain.Limits;

/// <summary>
/// Running USD-equivalent usage for one user, operation, period and period start (KYC-003). Rows are
/// written only by the atomic upsert in the Infrastructure usage store, never tracked by EF handlers.
/// </summary>
public sealed class LimitUsage
{
    // Required by EF Core.
    private LimitUsage() { }

    public Guid UserId { get; private set; }

    public LimitOperation Operation { get; private set; }

    public LimitPeriod Period { get; private set; }

    /// <summary>UTC day for <see cref="LimitPeriod.Daily"/>, first day of the UTC month for Monthly.</summary>
    public DateOnly PeriodStart { get; private set; }

    public decimal UsedAmountUsd { get; private set; }
}
