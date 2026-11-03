using System.Diagnostics;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Logging;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;

namespace CoinBucket.BuildingBlocks.Infrastructure.Email;

internal sealed partial class SmtpEmailSender(IOptions<EmailOptions> options, ILogger<SmtpEmailSender> logger)
    : IEmailSender
{
    private const int TimeoutMilliseconds = 10_000;

    private static readonly ActivitySource ActivitySource = new("CoinBucket.Email");

    public async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        using var activity = ActivitySource.StartActivity("email.send");
        activity?.SetTag("email.category", message.Category);
        activity?.SetTag("email.recipient", PiiMasker.MaskEmail(message.To));

        var settings = options.Value;
        var recipient = PiiMasker.MaskEmail(message.To);
        LogSending(logger, message.Category, recipient);

        using var client = new SmtpClient { Timeout = TimeoutMilliseconds };
        await client.ConnectAsync(
            settings.Smtp.Host,
            settings.Smtp.Port,
            ToSecureSocket(settings.Smtp.SecureSocket),
            ct
        );

        if (!string.IsNullOrEmpty(settings.Smtp.Username))
        {
            await client.AuthenticateAsync(settings.Smtp.Username, settings.Smtp.Password ?? string.Empty, ct);
        }

        await client.SendAsync(BuildMessage(settings, message), ct);
        await client.DisconnectAsync(quit: true, ct);
    }

    private static MimeMessage BuildMessage(EmailOptions settings, EmailMessage message)
    {
        var mime = new MimeMessage();
        mime.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
        mime.To.Add(MailboxAddress.Parse(message.To));
        mime.Subject = message.Subject;

        if (message.Headers is not null)
        {
            foreach (var (key, value) in message.Headers)
            {
                mime.Headers.Add(key, value);
            }
        }

        mime.Body = new BodyBuilder { TextBody = message.TextBody, HtmlBody = message.HtmlBody }.ToMessageBody();
        return mime;
    }

    private static SecureSocketOptions ToSecureSocket(SmtpSecureSocket secureSocket) =>
        secureSocket switch
        {
            SmtpSecureSocket.None => SecureSocketOptions.None,
            SmtpSecureSocket.StartTls => SecureSocketOptions.StartTls,
            SmtpSecureSocket.SslOnConnect => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.Auto,
        };

    [LoggerMessage(Level = LogLevel.Debug, Message = "Sending {Category} email to {Recipient}")]
    private static partial void LogSending(ILogger logger, string category, string recipient);
}
