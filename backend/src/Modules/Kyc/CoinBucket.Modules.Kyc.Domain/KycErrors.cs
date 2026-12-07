using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Kyc.Domain;

/// <summary>Expected Kyc failures. Codes are stable; clients may branch on them.</summary>
public static class KycErrors
{
    public static readonly Error ApplicantNotFound = Error.NotFound(
        "Kyc.ApplicantNotFound",
        "No KYC applicant exists for this user."
    );

    public static readonly Error VerificationNotFound = Error.NotFound(
        "Kyc.VerificationNotFound",
        "The KYC verification was not found."
    );

    public static readonly Error TierAlreadyGranted = Error.Conflict(
        "Kyc.TierAlreadyGranted",
        "This account already holds the requested tier."
    );

    public static readonly Error TierPrerequisiteMissing = Error.Conflict(
        "Kyc.TierPrerequisiteMissing",
        "The prerequisites for the requested tier are not met."
    );

    public static readonly Error VerificationAlreadyInProgress = Error.Conflict(
        "Kyc.VerificationAlreadyInProgress",
        "A verification is already in progress for this tier."
    );

    public static readonly Error InvalidStatusTransition = Error.Conflict(
        "Kyc.InvalidStatusTransition",
        "The KYC verification cannot transition to that status."
    );

    public static readonly Error ConcurrentUpdate = Error.Conflict(
        "Kyc.ConcurrentUpdate",
        "The KYC record was changed by another request. Reload and try again."
    );

    public static readonly Error ReviewNotFound = Error.NotFound("Kyc.ReviewNotFound", "The KYC review was not found.");

    public static readonly Error ReviewAlreadyDecided = Error.Conflict(
        "Kyc.ReviewAlreadyDecided",
        "This KYC review has already been decided."
    );

    public static readonly Error ReviewAlreadyClaimed = Error.Conflict(
        "Kyc.ReviewAlreadyClaimed",
        "Another reviewer has already claimed this KYC review. Reload the queue and try again."
    );

    public static readonly Error CannotReviewOwnApplication = Error.Forbidden(
        "Kyc.CannotReviewOwnApplication",
        "A reviewer cannot decide their own KYC application."
    );

    /// <summary>KYC-003: the rolling usage plus the requested amount would exceed the tier cap (HTTP 403).</summary>
    public static Error LimitExceeded(decimal? remainingUsd, string operation, string period) =>
        Error.Forbidden(
            "Kyc.LimitExceeded",
            remainingUsd is { } remaining
                ? $"The {operation} amount exceeds your {period} limit. Remaining: {remaining:N2} USD."
                : $"The {operation} amount exceeds your {period} limit for your KYC tier."
        );

    /// <summary>KYC-003: the tier's cap is zero, so the operation is not allowed at all (HTTP 403).</summary>
    public static readonly Error TierInsufficient = Error.Forbidden(
        "Kyc.TierInsufficient",
        "Your KYC tier does not allow this operation. Verify your identity to raise your limits."
    );

    public static readonly Error InvalidAction = Error.Failure(
        "Kyc.InvalidAction",
        "Unknown limit action; expected one of: trade, deposit, withdraw."
    );

    public static readonly Error WebhookNotConfigured = Error.Failure(
        "Kyc.WebhookNotConfigured",
        "The KYC webhook is not configured (Kyc:WebhookSecret is empty)."
    );

    public static readonly Error WebhookSignatureInvalid = Error.Unauthorized(
        "Kyc.WebhookSignatureInvalid",
        "The webhook signature is invalid."
    );

    /// <summary>Provider webhook signature mismatch (KYC-002-BE2).</summary>
    public static readonly Error InvalidWebhookSignature = Error.Unauthorized(
        "Kyc.InvalidWebhookSignature",
        "The provider webhook signature is invalid."
    );

    public static readonly Error ProviderUnavailable = Error.Unavailable(
        "Kyc.ProviderUnavailable",
        "The KYC provider is temporarily unavailable. Please try again later."
    );

    public static readonly Error ProviderLevelNotConfigured = Error.Failure(
        "Kyc.ProviderLevelNotConfigured",
        "No provider level is configured for this tier."
    );

    public static readonly Error WebhookPayloadInvalid = Error.Failure(
        "Kyc.WebhookPayloadInvalid",
        "The webhook payload is not valid JSON."
    );

    public static readonly Error ProviderDisabled = Error.Failure(
        "Kyc.ProviderDisabled",
        "This endpoint is only available with the simulated KYC provider."
    );

    public static readonly Error NotApplicantReference = Error.Forbidden(
        "Kyc.NotApplicantReference",
        "The provider reference does not belong to the current user."
    );
}
