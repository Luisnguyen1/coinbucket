namespace CoinBucket.Modules.Kyc.Domain.Verifications;

/// <summary>Lifecycle of one provider verification attempt (KYC-001/002). Stored as a string.</summary>
public enum VerificationStatus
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
