using CoinBucket.Modules.Identity.Application.Email;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;
using MimeKit.Text;

namespace CoinBucket.Modules.Identity.Infrastructure.Email;

/// <summary>
/// Sends transactional email over SMTP with MailKit. Local development uses the Mailpit container
/// (localhost:1025, no auth); production credentials come from the Email configuration section.
/// </summary>
internal sealed class MailKitEmailSender(EmailOptions options, ILogger<MailKitEmailSender> logger) : IEmailSender
{
    public async Task SendAsync(string toEmail, EmailContent email, CancellationToken cancellationToken)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(options.Smtp.FromName, options.Smtp.From));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = email.Subject;
        message.Body = new Multipart("alternative")
        {
            // Clients render the last part they understand: plain text first, HTML last.
            new TextPart(TextFormat.Plain) { Text = email.TextBody },
            new TextPart(TextFormat.Html) { Text = email.HtmlBody },
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(
            options.Smtp.Host,
            options.Smtp.Port,
            SecureSocketOptions.StartTlsWhenAvailable,
            cancellationToken
        );

        if (!string.IsNullOrEmpty(options.Smtp.Username))
        {
            await client.AuthenticateAsync(
                options.Smtp.Username,
                options.Smtp.Password ?? string.Empty,
                cancellationToken
            );
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);

        // Recipient addresses and bodies stay out of the logs (PII / one-time tokens).
        logger.EmailDelivered(email.Subject);
    }
}

internal static partial class MailKitEmailSenderLog
{
    [LoggerMessage(EventId = 2201, Level = LogLevel.Information, Message = "Email delivered: {Subject}")]
    public static partial void EmailDelivered(this ILogger logger, string subject);
}
