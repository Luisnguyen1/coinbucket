using System.Net;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.Modules.Identity.Application.Abstractions;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.Extensions.Configuration;

namespace CoinBucket.Modules.Identity.Infrastructure.Email;

internal sealed class IdentityEmails(IEmailQueue queue, IConfiguration configuration) : IIdentityEmails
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

    public Task SendAccountLockedAsync(User user, CancellationToken cancellationToken)
    {
        var lockoutMinutes = configuration.GetValue("Identity:Lockout:LockoutMinutes", 15);
        var link = $"{configuration["App:FrontendBaseUrl"]?.TrimEnd('/')}/forgot-password";
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DisplayName"] = WebUtility.HtmlEncode(user.DisplayName),
            ["Link"] = WebUtility.HtmlEncode(link),
            ["LockoutMinutes"] = lockoutMinutes.ToString(),
        };

        return SendFromTemplatesAsync(
            user,
            "Your CoinBucket account is locked",
            "account-locked",
            values,
            cancellationToken
        );
    }

    public Task SendAccountExistsAsync(User user, CancellationToken cancellationToken)
    {
        var link = $"{configuration["App:FrontendBaseUrl"]?.TrimEnd('/')}/login";
        var values = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["DisplayName"] = WebUtility.HtmlEncode(user.DisplayName),
            ["Link"] = WebUtility.HtmlEncode(link),
        };

        return SendFromTemplatesAsync(
            user,
            "You already have a CoinBucket account",
            "account-exists",
            values,
            cancellationToken
        );
    }

    private Task SendFromTemplatesAsync(
        User user,
        string subject,
        string template,
        IReadOnlyDictionary<string, string> values,
        CancellationToken cancellationToken
    )
    {
        var content = Render($"{template}.html", values);
        var html = Render(
            "_layout.html",
            new Dictionary<string, string>(values, StringComparer.Ordinal)
            {
                ["Subject"] = subject,
                ["Content"] = content,
            }
        );
        var text = Render($"{template}.txt", values);

        return queue
            .EnqueueAsync(new EmailMessage(user.Email!, subject, html, text, template), cancellationToken)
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
