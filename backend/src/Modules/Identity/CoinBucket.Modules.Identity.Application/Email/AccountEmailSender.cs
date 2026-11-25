using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>
/// Builds and sends the account emails (verification, password reset, new-device alert, account locked,
/// account exists). Delivery is best-effort: a failed send is logged and swallowed because the user can
/// always request a new email via the resend/reset endpoints — registration and sign-in must not fail
/// because of SMTP.
/// </summary>
internal sealed class AccountEmailSender(
    UserManager<User> userManager,
    IEmailSender emailSender,
    EmailOptions options,
    TimeProvider timeProvider,
    ILogger<AccountEmailSender> logger
)
{
    public Task SendVerificationEmailAsync(User user, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            userManager.GenerateEmailConfirmationTokenAsync,
            (name, url, code) => EmailTemplates.VerificationEmail(name, url, code),
            "verify-email",
            EmailLog.VerificationEmailFailed,
            cancellationToken
        );

    public Task SendPasswordResetEmailAsync(User user, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            userManager.GeneratePasswordResetTokenAsync,
            (name, url, code) => EmailTemplates.PasswordResetEmail(name, url, code),
            "reset-password",
            EmailLog.PasswordResetEmailFailed,
            cancellationToken
        );

    /// <summary>Tells the account owner that a duplicate sign-up was attempted (no account is created).</summary>
    public Task SendAccountExistsEmailAsync(User user, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            "account-exists",
            EmailLog.AccountExistsEmailFailed,
            EmailTemplates.AccountExistsEmail(user.DisplayName, $"{Frontend}/login", user.AntiPhishingCode),
            cancellationToken
        );

    /// <summary>Security notice after the lockout kicked in (ACC-005).</summary>
    public Task SendAccountLockedEmailAsync(User user, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            "account-locked",
            EmailLog.AccountLockedEmailFailed,
            EmailTemplates.AccountLockedEmail(user.DisplayName, $"{Frontend}/forgot-password", user.AntiPhishingCode),
            cancellationToken
        );

    /// <summary>Security notice after a recovery code completed a 2FA sign-in (SEC-001-BE2).</summary>
    public Task SendRecoveryCodeUsedEmailAsync(User user, int recoveryCodesLeft, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            "recovery-code-used",
            EmailLog.RecoveryCodeUsedEmailFailed,
            EmailTemplates.RecoveryCodeUsedEmail(
                user.DisplayName,
                recoveryCodesLeft,
                $"{Frontend}/account/security",
                user.AntiPhishingCode
            ),
            cancellationToken
        );

    public Task SendNewDeviceLoginEmailAsync(User user, DeviceMetadata device, CancellationToken cancellationToken)
    {
        try
        {
            var email = EmailTemplates.NewDeviceLoginEmail(
                user.DisplayName,
                device.DeviceName ?? "Unknown device",
                device.Browser ?? "Unknown",
                device.Os ?? "Unknown",
                device.Ip,
                timeProvider.GetUtcNow(),
                $"{Frontend}/forgot-password",
                $"{Frontend}/account/security",
                user.AntiPhishingCode
            );
            return emailSender.SendAsync(user.Email!, "new-device-login", email, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logger.NewDeviceEmailFailed(user.Id, exception);
            return Task.CompletedTask;
        }
    }

    private string Frontend => options.FrontendBaseUrl.TrimEnd('/');

    private Task SendAsync(
        User user,
        string category,
        Action<ILogger, Guid, Exception> logFailure,
        EmailContent content,
        CancellationToken cancellationToken
    )
    {
        try
        {
            return emailSender.SendAsync(user.Email!, category, content, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logFailure(logger, user.Id, exception);
            return Task.CompletedTask;
        }
    }

    private async Task SendAsync(
        User user,
        Func<User, Task<string>> generateToken,
        Func<string, string, string?, EmailContent> template,
        string path,
        Action<ILogger, Guid, Exception> logFailure,
        CancellationToken cancellationToken
    )
    {
        try
        {
            var token = await generateToken(user);
            var idParam = path == "reset-password" ? "uid" : "userId";
            var url = $"{Frontend}/{path}?{idParam}={user.Id}&token={Uri.EscapeDataString(token)}";
            await emailSender.SendAsync(
                user.Email!,
                path,
                template(user.DisplayName, url, user.AntiPhishingCode),
                cancellationToken
            );
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception exception)
        {
            logFailure(logger, user.Id, exception);
        }
    }
}
