namespace CoinBucket.Modules.Notifications.Application.Abstractions;

public sealed record RenderedEmail(string Subject, string HtmlBody, string TextBody);

public interface IEmailTemplateRenderer
{
    Task<RenderedEmail> RenderAsync(
        string templateKey,
        int templateVersion,
        string locale,
        object model,
        CancellationToken cancellationToken = default
    );
}
