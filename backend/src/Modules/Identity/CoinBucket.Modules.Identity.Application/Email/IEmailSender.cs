namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>One outgoing transactional email: subject plus plain-text and HTML alternatives.</summary>
public sealed record EmailContent(string Subject, string TextBody, string HtmlBody);

/// <summary>Sends transactional emails. Implemented with MailKit SMTP in Infrastructure; Mailpit in local dev.</summary>
public interface IEmailSender
{
    Task SendAsync(string toEmail, EmailContent email, CancellationToken cancellationToken);
}
