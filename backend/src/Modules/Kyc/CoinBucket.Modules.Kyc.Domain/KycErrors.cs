using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Kyc.Domain;

public static class KycErrors
{
    public static readonly Error ProfileNotFound = Error.NotFound(
        "Kyc.ProfileNotFound",
        "No KYC application exists for this user."
    );

    public static readonly Error AlreadyInProgress = Error.Conflict(
        "Kyc.AlreadyInProgress",
        "A KYC application is already in progress for this account."
    );

    public static readonly Error AlreadyAtTier = Error.Conflict(
        "Kyc.AlreadyAtTier",
        "This account already holds the requested tier; only an upgrade can be submitted."
    );

    public static readonly Error ReviewNotFound = Error.NotFound("Kyc.ReviewNotFound", "The KYC review was not found.");

    public static readonly Error ReviewAlreadyDecided = Error.Conflict(
        "Kyc.ReviewAlreadyDecided",
        "This KYC review has already been decided."
    );

    public static readonly Error CannotReviewOwnApplication = Error.Forbidden(
        "Kyc.CannotReviewOwnApplication",
        "A reviewer cannot decide their own KYC application."
    );

    public static Error LimitExceeded(decimal amountUsd, decimal limitUsd, string period) =>
        Error.Failure(
            "Kyc.LimitExceeded",
            $"The amount ({amountUsd:N2} USD) exceeds the {period} limit ({limitUsd:N2} USD) for your KYC tier."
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

    public static readonly Error InvalidTransition = Error.Conflict(
        "Kyc.InvalidTransition",
        "The KYC status cannot change in this way right now."
    );
}
