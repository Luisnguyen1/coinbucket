using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Identity.Domain.Users;

public static class IdentityErrors
{
    public static readonly Error EmailTaken = Error.Conflict(
        "Identity.EmailTaken",
        "An account with this email already exists."
    );

    // Deliberately generic so callers cannot tell whether the email exists.
    public static readonly Error InvalidCredentials = Error.Unauthorized(
        "Identity.InvalidCredentials",
        "Email or password is incorrect."
    );

    public static readonly Error LockedOut = Error.Forbidden(
        "Identity.LockedOut",
        "The account is temporarily locked because of too many failed sign-in attempts."
    );

    public static readonly Error InvalidRefreshToken = Error.Unauthorized(
        "Identity.InvalidRefreshToken",
        "The session has expired. Please sign in again."
    );

    public static readonly Error UserNotFound = Error.NotFound("Identity.UserNotFound", "The user was not found.");

    public static readonly Error InvalidVerificationToken = Error.Failure(
        "Identity.InvalidVerificationToken",
        "The verification link is invalid or has expired."
    );

    public static readonly Error EmailAlreadyVerified = Error.Conflict(
        "Identity.EmailAlreadyVerified",
        "This email address is already verified."
    );

    public static readonly Error TooManyRequests = Error.TooManyRequests(
        "Identity.TooManyRequests",
        "Too many requests. Please try again later."
    );

    public static readonly Error TooManyAttempts = Error.TooManyRequests(
        "Identity.TooManyAttempts",
        "Too many attempts for this account. Please try again later."
    );

    public static readonly Error InvalidResetToken = Error.Failure(
        "Identity.InvalidResetToken",
        "The password reset link is invalid or has expired."
    );

    public static readonly Error InvalidPassword = Error.Failure(
        "Identity.InvalidPassword",
        "The current password is incorrect."
    );

    public static readonly Error ProfileUpdateFailed = Error.Failure(
        "Identity.ProfileUpdateFailed",
        "The profile could not be updated. Please try again."
    );

    public static readonly Error ExternalLoginDisabled = Error.NotFound(
        "Identity.ExternalLoginDisabled",
        "This sign-in provider is not available."
    );

    public static readonly Error ExternalLoginFailed = Error.Unauthorized(
        "Identity.ExternalLoginFailed",
        "The external sign-in could not be completed. Please try again."
    );

    // Never sign the caller in automatically: an unlinked provider account must not take over an existing email.
    public static readonly Error ExternalAccountNotLinked = Error.Conflict(
        "Identity.ExternalAccountNotLinked",
        "An account with this email already exists. Sign in with your password and link Google from the settings page."
    );

    public static readonly Error ExternalLoginAlreadyLinked = Error.Conflict(
        "Identity.ExternalLoginAlreadyLinked",
        "This Google account is already linked to another CoinBucket account."
    );

    public static readonly Error ExternalEmailNotVerified = Error.Failure(
        "Identity.ExternalEmailNotVerified",
        "The provider did not confirm this email address. Verify it with the provider and try again."
    );

    public static readonly Error ExternalLoginNotFound = Error.NotFound(
        "Identity.ExternalLoginNotFound",
        "This sign-in method is not linked to your account."
    );

    public static readonly Error CannotRemoveLastLoginMethod = Error.Conflict(
        "Identity.CannotRemoveLastLoginMethod",
        "Set a password or link another sign-in method before removing this one."
    );

    public static readonly Error InvalidLinkTicket = Error.Failure(
        "Identity.InvalidLinkTicket",
        "The link request is invalid or has expired. Start the link again from the settings page."
    );
}
