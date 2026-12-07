namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>Money-moving operation a KYC tier limit applies to (KYC-003).</summary>
public enum KycLimitOperation
{
    Trade = 0,

    Deposit = 1,

    Withdrawal = 2,
}
