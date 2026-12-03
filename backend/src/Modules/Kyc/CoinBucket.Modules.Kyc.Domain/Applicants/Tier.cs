namespace CoinBucket.Modules.Kyc.Domain.Applicants;

/// <summary>
/// Verification tiers (KYC-001). Tier 0 is granted by email verification, Tier 1 by identity
/// verification, Tier 2 by address and proof-of-funds verification.
/// </summary>
public enum Tier
{
    Tier0 = 0,

    Tier1 = 1,

    Tier2 = 2,
}
