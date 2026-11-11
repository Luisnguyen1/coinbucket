using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;

namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>
/// Builds and sends the account emails (verification, password reset). Delivery is best-effort:
/// a failed SMTP send is logged and swallowed because the user can always request a new email via
/// the resend/reset endpoints — registration and forgot-password must not fail because of SMTP.
/// </summary>
internal sealed class AccountEmailSender(
    UserManager<User> userManager,
    IEmailSender emailSender,
    EmailOptions options,
    ILogger<AccountEmailSender> logger
)
{
    public Task SendVerificationEmailAsync(User user, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            userManager.GenerateEmailConfirmationTokenAsync,
            EmailTemplates.VerificationEmail,
            "verify-email",
            EmailLog.VerificationEmailFailed,
            cancellationToken
        );

    public Task SendPasswordResetEmailAsync(User user, CancellationToken cancellationToken) =>
        SendAsync(
            user,
            userManager.GeneratePasswordResetTokenAsync,
            EmailTemplates.PasswordResetEmail,
            "reset-password",
            EmailLog.PasswordResetEmailFailed,
            cancellationToken
        );

    private async Task SendAsync(
        User user,
        Func<User, Task<string>> generateToken,
        Func<string, string, EmailContent> template,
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
            await emailSender.SendAsync(user.Email!, template(user.DisplayName, url), cancellationToken);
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
