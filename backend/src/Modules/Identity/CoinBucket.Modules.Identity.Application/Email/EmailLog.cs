using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>Source-generated log events for email delivery (never log tokens, bodies or full PII).</summary>
internal static partial class EmailLog
{
    [LoggerMessage(
        EventId = 2101,
        Level = LogLevel.Warning,
        Message = "Failed to send email verification message for user {UserId}"
    )]
    public static partial void VerificationEmailFailed(this ILogger logger, Guid userId, Exception exception);

    [LoggerMessage(
        EventId = 2102,
        Level = LogLevel.Warning,
        Message = "Failed to send password reset message for user {UserId}"
    )]
    public static partial void PasswordResetEmailFailed(this ILogger logger, Guid userId, Exception exception);

    [LoggerMessage(
        EventId = 2103,
        Level = LogLevel.Warning,
        Message = "Failed to send new-device alert for user {UserId}"
    )]
    public static partial void NewDeviceEmailFailed(this ILogger logger, Guid userId, Exception exception);

    [LoggerMessage(
        EventId = 2104,
        Level = LogLevel.Warning,
        Message = "Failed to send account-exists notice for user {UserId}"
    )]
    public static partial void AccountExistsEmailFailed(this ILogger logger, Guid userId, Exception exception);

    [LoggerMessage(
        EventId = 2105,
        Level = LogLevel.Warning,
        Message = "Failed to send account-locked notice for user {UserId}"
    )]
    public static partial void AccountLockedEmailFailed(this ILogger logger, Guid userId, Exception exception);

    [LoggerMessage(
        EventId = 2106,
        Level = LogLevel.Warning,
        Message = "Failed to send recovery-code-used notice for user {UserId}"
    )]
    public static partial void RecoveryCodeUsedEmailFailed(this ILogger logger, Guid userId, Exception exception);
}
