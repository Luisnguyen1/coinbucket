using CoinBucket.Modules.Kyc.Contracts;
using CoinBucket.Modules.Kyc.Domain.Applicants;
using CoinBucket.Modules.Kyc.Domain.Limits;
using CoinBucket.Modules.Kyc.Domain.Verifications;

namespace CoinBucket.Modules.Kyc.Application;

/// <summary>Maps domain enums to the public Contracts enums. Domain never references Contracts.</summary>
internal static class KycContractMapping
{
    public static KycLimitOperation ToContract(this LimitOperation operation) =>
        operation switch
        {
            LimitOperation.Trade => KycLimitOperation.Trade,
            LimitOperation.Deposit => KycLimitOperation.Deposit,
            LimitOperation.Withdrawal => KycLimitOperation.Withdrawal,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown limit operation."),
        };

    public static LimitOperation ToDomain(this KycLimitOperation operation) =>
        operation switch
        {
            KycLimitOperation.Trade => LimitOperation.Trade,
            KycLimitOperation.Deposit => LimitOperation.Deposit,
            KycLimitOperation.Withdrawal => LimitOperation.Withdrawal,
            _ => throw new ArgumentOutOfRangeException(nameof(operation), operation, "Unknown limit operation."),
        };

    public static KycTier ToContract(this Tier tier) =>
        tier switch
        {
            Tier.Tier0 => KycTier.Tier0,
            Tier.Tier1 => KycTier.Tier1,
            Tier.Tier2 => KycTier.Tier2,
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown KYC tier."),
        };

    public static Tier ToDomain(this KycTier tier) =>
        tier switch
        {
            KycTier.Tier0 => Tier.Tier0,
            KycTier.Tier1 => Tier.Tier1,
            KycTier.Tier2 => Tier.Tier2,
            _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, "Unknown KYC tier."),
        };

    public static KycVerificationState ToContract(this VerificationStatus status) =>
        status switch
        {
            VerificationStatus.Initiated => KycVerificationState.Initiated,
            VerificationStatus.Pending => KycVerificationState.Pending,
            VerificationStatus.InReview => KycVerificationState.InReview,
            VerificationStatus.Approved => KycVerificationState.Approved,
            VerificationStatus.Rejected => KycVerificationState.Rejected,
            VerificationStatus.ResubmissionRequested => KycVerificationState.ResubmissionRequested,
            VerificationStatus.Expired => KycVerificationState.Expired,
            VerificationStatus.Cancelled => KycVerificationState.Cancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown verification status."),
        };

    /// <summary>Lowercase wire form used by the legacy profile DTO and KycStatusChangedIntegrationEvent.</summary>
    public static string ToWireForm(this VerificationStatus status) =>
        status switch
        {
            VerificationStatus.Initiated or VerificationStatus.Pending => "pending",
            VerificationStatus.InReview => "in_review",
            VerificationStatus.Approved => "approved",
            VerificationStatus.Rejected or VerificationStatus.ResubmissionRequested => "rejected",
            VerificationStatus.Expired => "expired",
            VerificationStatus.Cancelled => "none",
            _ => "none",
        };

    public static string ToWireForm(this KycVerificationState status) =>
        status switch
        {
            KycVerificationState.Initiated or KycVerificationState.Pending => "pending",
            KycVerificationState.InReview => "in_review",
            KycVerificationState.Approved => "approved",
            KycVerificationState.Rejected or KycVerificationState.ResubmissionRequested => "rejected",
            KycVerificationState.Expired => "expired",
            KycVerificationState.Cancelled => "none",
            _ => "none",
        };
}
