using System.Net;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;

namespace CoinBucket.Modules.Identity.Infrastructure.Email;

internal sealed class IdentityEmails(IEmailQueue queue) : IIdentityEmails
{
    private const int ExpiresInHours = 24;

    public Task SendEmailVerificationAsync(User user, string link, CancellationToken cancellationToken)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DisplayName"] = WebUtility.HtmlEncode(user.DisplayName),
            ["Link"] = WebUtility.HtmlEncode(link),
            ["ExpiresInHours"] = ExpiresInHours.ToString(),
        };

        var content = Render("verify-email.html", values);
        var html = Render(
            "_layout.html",
            new Dictionary<string, string>(values, StringComparer.Ordinal)
            {
                ["Subject"] = "Confirm your CoinBucket email",
                ["Content"] = content,
            }
        );

        var text = Render(
            "verify-email.txt",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["DisplayName"] = user.DisplayName,
                ["Link"] = link,
                ["ExpiresInHours"] = ExpiresInHours.ToString(),
            }
        );

        return queue
            .EnqueueAsync(
                new EmailMessage(user.Email!, "Confirm your CoinBucket email", html, text, "verify-email"),
                cancellationToken
            )
            .AsTask();
    }

    private static string Render(string template, IReadOnlyDictionary<string, string> values)
    {
        var assembly = typeof(IdentityEmails).Assembly;
        var resource = $"{typeof(IdentityEmails).Namespace}.Templates.{template}";
        using var stream =
            assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"Email template '{resource}' was not embedded.");
        using var reader = new StreamReader(stream);
        var content = reader.ReadToEnd();

        foreach (var (key, value) in values)
        {
            content = content.Replace($"{{{{{key}}}}}", value, StringComparison.Ordinal);
        }

        return content;
    }
}
