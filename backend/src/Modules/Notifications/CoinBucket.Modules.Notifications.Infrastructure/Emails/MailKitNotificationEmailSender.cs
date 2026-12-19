using CoinBucket.Modules.Notifications.Application.Abstractions;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using MimeKit;
using MimeKit.Text;

namespace CoinBucket.Modules.Notifications.Infrastructure.Emails;

/// <summary>
/// Sends notification emails over SMTP with MailKit (the module's own INotificationEmailSender port, kept
/// independent of Identity's MailKit sender by design). Local development uses the Mailpit container
/// (localhost:1025, no auth); production credentials come from the shared Email:Smtp configuration section.
/// </summary>
internal sealed partial class MailKitNotificationEmailSender(
    NotificationSmtpOptions options,
    ILogger<MailKitNotificationEmailSender> logger
) : INotificationEmailSender
{
    public async Task SendAsync(string toEmail, EmailContent email, CancellationToken cancellationToken)
    {
        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(options.FromName, options.From));
        message.To.Add(MailboxAddress.Parse(toEmail));
        message.Subject = email.Subject;
        message.Body = new Multipart("alternative")
        {
            // Clients render the last part they understand: plain text first, HTML last.
            new TextPart(TextFormat.Plain) { Text = email.TextBody },
            new TextPart(TextFormat.Html) { Text = email.HtmlBody },
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(options.Host, options.Port, ToSecureSocket(options.SecureSocket), cancellationToken);

        if (!string.IsNullOrEmpty(options.Username))
        {
            await client.AuthenticateAsync(options.Username, options.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(quit: true, cancellationToken);

        // Recipient addresses and bodies stay out of the logs (PII / personalization data).
        LogEmailDelivered(email.Subject);
    }

    private static SecureSocketOptions ToSecureSocket(string? mode) =>
        mode?.Trim().ToLowerInvariant() switch
        {
            "none" => SecureSocketOptions.None,
            "starttls" => SecureSocketOptions.StartTls,
            "sslonconnect" => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.StartTlsWhenAvailable,
        };

    [LoggerMessage(EventId = 2501, Level = LogLevel.Information, Message = "Notification email delivered: {Subject}")]
    private partial void LogEmailDelivered(string subject);
}
