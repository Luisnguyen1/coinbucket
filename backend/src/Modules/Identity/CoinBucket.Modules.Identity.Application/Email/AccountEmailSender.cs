using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>
/// Builds and sends the account emails (verification, password reset, new-device alert). Delivery is
/// best-effort: a failed SMTP send is logged and swallowed because the user can always request a new
/// email via the resend/reset endpoints — registration and forgot-password must not fail because of SMTP.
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

    public Task SendNewDeviceLoginEmailAsync(User user, DeviceMetadata device, CancellationToken cancellationToken)
    {
        try
        {
            var baseUrl = options.FrontendBaseUrl.TrimEnd('/');
            var email = EmailTemplates.NewDeviceLoginEmail(
                user.DisplayName,
                device.DeviceName ?? "Unknown device",
                device.Browser ?? "Unknown",
                device.Os ?? "Unknown",
                device.Ip,
                timeProvider.GetUtcNow(),
                $"{baseUrl}/forgot-password",
                $"{baseUrl}/security/sessions",
                user.AntiPhishingCode
            );
            return emailSender.SendAsync(user.Email!, email, cancellationToken);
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
            var url =
                $"{options.FrontendBaseUrl.TrimEnd('/')}/{path}?userId={user.Id}&token={Uri.EscapeDataString(token)}";
            await emailSender.SendAsync(
                user.Email!,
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
