namespace CoinBucket.Modules.Kyc.Domain.Limits;

/// <summary>Reporting period a tier limit applies to (KYC-003). Both use UTC boundaries.</summary>
public enum LimitPeriod
{
    Daily = 0,

    Monthly = 1,
}
