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
}
