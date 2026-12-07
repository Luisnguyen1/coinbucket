namespace CoinBucket.Modules.Kyc.Domain.Limits;

/// <summary>Money-moving operation a tier limit applies to (KYC-003).</summary>
public enum LimitOperation
{
    Trade = 0,

    Deposit = 1,

    Withdrawal = 2,
}
