using CoinBucket.BuildingBlocks.Domain.Results;

namespace CoinBucket.Modules.Audit.Domain;

public static class AuditErrors
{
    public static readonly Error PasswordVerificationUnavailable = Error.Failure(
        "Audit.PasswordVerificationUnavailable",
        "Account closure is temporarily unavailable: the password check is not wired up yet. Please contact support."
    );

    public static readonly Error InvalidConfirmationText = Error.Failure(
        "Audit.InvalidConfirmationText",
        $"Confirmation text must be exactly \"{AccountClosure.ConfirmationText}\"."
    );

    public static readonly Error PasswordMismatch = Error.Forbidden(
        "Audit.PasswordMismatch",
        "Password verification failed. Check your password and try again."
    );

    public static readonly Error AccountAlreadyClosed = Error.Conflict(
        "Audit.AccountAlreadyClosed",
        "This account has already been closed."
    );

    public static readonly Error InvalidPageSize = Error.Failure("Audit.InvalidPageSize", "Invalid page size.");
}

/// <summary>Shared constants for the account-closure flow (AUD-003).</summary>
public static class AccountClosure
{
    /// <summary>The exact string a user must type to confirm closing their account.</summary>
    public const string ConfirmationText = "CLOSE MY ACCOUNT";
}
