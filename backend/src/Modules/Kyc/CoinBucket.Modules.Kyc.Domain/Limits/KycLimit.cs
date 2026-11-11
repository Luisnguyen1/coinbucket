namespace CoinBucket.Modules.Kyc.Domain.Limits;

public enum KycLimitAction
{
    Trade = 0,

    Deposit = 1,

    Withdraw = 2,
}

public enum KycLimitPeriod
{
    Daily = 0,

    Monthly = 1,
}

/// <summary>
/// One USD-equivalent cap per (tier, action, period) — KYC-003. Editable at runtime through the admin
/// API without a deploy; seeded with defaults by the initial migration. A cap of 0 blocks the action
/// entirely (e.g. withdrawals at Tier 0).
/// </summary>
public sealed class KycLimit
{
    // Required by EF Core.
    private KycLimit() { }

    public Profiles.KycTier Tier { get; private set; }

    public KycLimitAction Action { get; private set; }

    public KycLimitPeriod Period { get; private set; }

    public decimal LimitUsd { get; private set; }

    public static KycLimit Create(
        Profiles.KycTier tier,
        KycLimitAction action,
        KycLimitPeriod period,
        decimal limitUsd
    ) =>
        new()
        {
            Tier = tier,
            Action = action,
            Period = period,
            LimitUsd = limitUsd,
        };

    public void Update(decimal limitUsd) => LimitUsd = limitUsd;
}
