namespace CoinBucket.Modules.Identity.Application.Email;

/// <summary>One outgoing transactional email: subject plus plain-text and HTML alternatives.</summary>
public sealed record EmailContent(string Subject, string TextBody, string HtmlBody);

/// <summary>Sends transactional emails. Delivery is provided by the shared BuildingBlocks email transport.</summary>
public interface IEmailSender
{
    /// <param name="category">Short delivery category ("verify-email", "reset-password", ...) for logs and tests.</param>
    Task SendAsync(string toEmail, string category, EmailContent email, CancellationToken cancellationToken);
}
