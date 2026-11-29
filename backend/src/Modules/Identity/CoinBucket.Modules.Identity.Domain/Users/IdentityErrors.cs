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

    /// <summary>Expired, already-used or malformed verification / reset token. Deliberately generic.</summary>
    public static readonly Error InvalidToken = Error.Failure(
        "Identity.InvalidToken",
        "The link is invalid or has expired. Please request a new one."
    );

    public static readonly Error EmailAlreadyVerified = Error.Conflict(
        "Identity.EmailAlreadyVerified",
        "This email address is already verified."
    );

    public static readonly Error TooManyRequests = Error.TooManyRequests(
        "Identity.TooManyRequests",
        "Too many requests. Please try again later."
    );

    /// <summary>Per-account credential throttle (ACC-005): independent of the caller's IP.</summary>
    public static readonly Error TooManyAttempts = Error.TooManyRequests(
        "Identity.TooManyAttempts",
        "Too many attempts for this account. Please try again later."
    );

    public static readonly Error ProfileUpdateFailed = Error.Failure(
        "Identity.ProfileUpdateFailed",
        "The profile could not be updated. Please retry."
    );

    /// <summary>Re-authentication failed: the supplied password is wrong. Used by security settings endpoints.</summary>
    public static readonly Error InvalidPassword = Error.Unauthorized(
        "Identity.InvalidPassword",
        "The password is incorrect."
    );

    public static readonly Error PasswordBreached = Error.Failure(
        "Identity.PasswordBreached",
        "This password appears in a public data breach. Please choose a different one."
    );

    public static readonly Error TwoFactorAlreadyEnabled = Error.Conflict(
        "Identity.TwoFactorAlreadyEnabled",
        "Two-factor authentication is already enabled."
    );

    public static readonly Error TwoFactorNotEnabled = Error.Conflict(
        "Identity.TwoFactorNotEnabled",
        "Two-factor authentication is not enabled for this account."
    );

    public static readonly Error TwoFactorNotConfigured = Error.Failure(
        "Identity.TwoFactorNotConfigured",
        "Two-factor setup has not been started. Call the setup endpoint first."
    );

    public static readonly Error InvalidTwoFactorCode = Error.Failure(
        "Identity.InvalidTwoFactorCode",
        "The two-factor code is invalid or has expired."
    );

    public static readonly Error InvalidTwoFactorChallenge = Error.Unauthorized(
        "Identity.InvalidTwoFactorChallenge",
        "The two-factor challenge is invalid or has expired. Please sign in again."
    );

    public static readonly Error SessionNotFound = Error.NotFound(
        "Identity.SessionNotFound",
        "The session was not found."
    );

    public static readonly Error ApiKeyNotFound = Error.NotFound(
        "Identity.ApiKeyNotFound",
        "The API key was not found."
    );

    public static readonly Error ApiKeyLimitReached = Error.Conflict(
        "Identity.ApiKeyLimitReached",
        "The maximum number of active API keys has been reached."
    );

    public static readonly Error WithdrawScopeRequiresIpWhitelist = Error.Failure(
        "Identity.WithdrawScopeRequiresIpWhitelist",
        "Withdraw scope requires a non-empty IP whitelist."
    );

    public static readonly Error InvalidIpWhitelist = Error.Failure(
        "Identity.InvalidIpWhitelist",
        "One or more IP whitelist entries are invalid."
    );

    public static readonly Error TwoFactorRequired = Error.Forbidden(
        "Identity.TwoFactorRequired",
        "Two-factor authentication is required for this action."
    );

    /// <summary>Admin tried to freeze their own account, which would lock them out of the console (ADM-002).</summary>
    public static readonly Error CannotFreezeSelf = Error.Conflict(
        "Identity.CannotFreezeSelf",
        "Administrators cannot freeze their own account."
    );

    /// <summary>Unknown, expired, already-consumed or malformed passkey challenge. Deliberately generic.</summary>
    public static readonly Error InvalidPasskeyChallenge = Error.Failure(
        "Identity.InvalidPasskeyChallenge",
        "The passkey request is invalid or has expired. Please try again."
    );

    /// <summary>Attestation or assertion failed WebAuthn verification. Deliberately generic.</summary>
    public static readonly Error InvalidPasskeyAssertion = Error.Unauthorized(
        "Identity.InvalidPasskeyAssertion",
        "The passkey could not be verified. Please try again."
    );

    /// <summary>The account has no active passkey to authenticate with (SEC-007).</summary>
    public static readonly Error PasskeyNotConfigured = Error.Failure(
        "Identity.PasskeyNotConfigured",
        "No passkey is registered for this account."
    );

    public static readonly Error PasskeyNotFound = Error.NotFound(
        "Identity.PasskeyNotFound",
        "The passkey was not found."
    );

    public static readonly Error PasskeyLimitReached = Error.Conflict(
        "Identity.PasskeyLimitReached",
        "The maximum number of passkeys per account has been reached. Remove one before adding another."
    );

    /// <summary>Signature counter regression detected: the credential was revoked and must be re-registered.</summary>
    public static readonly Error PasskeyCloneSuspected = Error.Unauthorized(
        "Identity.PasskeyCloneSuspected",
        "This passkey may have been cloned and has been disabled for your safety. Please re-register it or contact support."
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

    public static readonly Error EmailNotVerified = Error.Forbidden(
        "Identity.EmailNotVerified",
        "Verify your email address before using this feature."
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
