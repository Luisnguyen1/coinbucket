namespace CoinBucket.Modules.Notifications.Application.Abstractions;

public sealed record EmailRequest(
    Guid? UserId,
    string ToEmail,
    string TemplateKey,
    int TemplateVersion,
    string Locale,
    string Category,
    object Model,
    string DedupKey
);

public interface IEmailQueue
{
    /// <summary>Enqueues an email idempotently by dedup key.</summary>
    Task EnqueueAsync(EmailRequest request, CancellationToken cancellationToken = default);
}
