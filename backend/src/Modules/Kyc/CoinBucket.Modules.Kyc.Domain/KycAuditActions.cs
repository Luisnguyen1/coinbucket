namespace CoinBucket.Modules.Kyc.Domain;

/// <summary>Stable audit action names owned by the Kyc module (AUD-001 convention: module.entity.verb).</summary>
public static class KycAuditActions
{
    public const string VerificationStarted = "kyc.verification.started";

    public const string VerificationStatusChanged = "kyc.verification.status_changed";

    public const string TierChanged = "kyc.tier.changed";

    public const string ReviewClaimed = "kyc.review.claimed";

    public const string ReviewNoteAdded = "kyc.review.note_added";

    public const string ReverificationRequested = "kyc.reverification.requested";

    public const string TierDowngraded = "kyc.tier.downgraded";
}
