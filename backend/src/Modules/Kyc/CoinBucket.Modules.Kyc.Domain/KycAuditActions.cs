namespace CoinBucket.Modules.Kyc.Domain;

/// <summary>Stable audit action names owned by the Kyc module (AUD-001 convention: module.entity.verb).</summary>
public static class KycAuditActions
{
    public const string VerificationStarted = "kyc.verification.started";

    public const string VerificationStatusChanged = "kyc.verification.status_changed";

    public const string TierChanged = "kyc.tier.changed";
}
