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
}
