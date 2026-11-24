using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.Modules.Identity.Application.Email;
using IdentityEmailSender = CoinBucket.Modules.Identity.Application.Email.IEmailSender;

namespace CoinBucket.Modules.Identity.Infrastructure.Email;

/// <summary>
/// Bridges the Identity module's email contract to the shared BuildingBlocks transport (SMTP in
/// production, Mailpit in local dev, in-memory in tests). Delivery happens on the background
/// dispatcher so request paths never wait for SMTP.
/// </summary>
internal sealed class QueuedEmailSender(IEmailQueue queue) : IdentityEmailSender
{
    public async Task SendAsync(
        string toEmail,
        string category,
        EmailContent email,
        CancellationToken cancellationToken
    ) =>
        await queue.EnqueueAsync(
            new EmailMessage(toEmail, email.Subject, email.HtmlBody, email.TextBody, category),
            cancellationToken
        );
}
