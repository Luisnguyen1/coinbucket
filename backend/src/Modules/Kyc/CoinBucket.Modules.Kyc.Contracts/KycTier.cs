namespace CoinBucket.Modules.Kyc.Contracts;

/// <summary>Public KYC tier (KYC-001). Mirrors the domain tier; Application maps between them.</summary>
public enum KycTier
{
    Tier0 = 0,

    Tier1 = 1,

    Tier2 = 2,
}

/// <summary>Public verification state, mirroring the domain lifecycle.</summary>
public enum KycVerificationState
{
    Initiated = 0,

    Pending = 1,

    InReview = 2,

    Approved = 3,

    Rejected = 4,

    ResubmissionRequested = 5,

    Expired = 6,

    Cancelled = 7,
}
