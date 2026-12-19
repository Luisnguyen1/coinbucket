using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Identity;

/// <summary>Emailed links must use the public site URL (App:FrontendBaseUrl), never the localhost dev default.</summary>
[Collection(ApiCollection.Name)]
public class PublicUrlTests(ApiFactory factory)
{
    private const string PublicUrl = "https://coinbucket.example.com";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Verify_and_reset_emails_link_to_the_configured_public_site()
    {
        await using var site = factory.WithWebHostBuilder(builder =>
            // Trailing slash on purpose: links must not end up with "//reset-password".
            builder.UseSetting("App:FrontendBaseUrl", PublicUrl + "/")
        );
        var client = site.CreateClient(
            new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") }
        );
        var email = $"public-url-{Guid.NewGuid():N}@example.com";

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = "Sup3rSecret!",
                displayName = "Url",
            },
            Ct
        );
        register.IsSuccessStatusCode.ShouldBeTrue();
        (await client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Accepted
        );

        var sender = site.Services.GetRequiredService<InMemoryEmailSender>();
        var verify = await WaitForEmailAsync(sender, email, "verify-email");
        var reset = await WaitForEmailAsync(sender, email, "reset-password");

        verify.HtmlBody.ShouldContain($"{PublicUrl}/verify-email");
        reset.HtmlBody.ShouldContain($"{PublicUrl}/reset-password");
        reset.TextBody.ShouldContain($"{PublicUrl}/reset-password");
        foreach (var message in new[] { verify, reset })
        {
            message.HtmlBody.ShouldNotContain("localhost");
            message.TextBody.ShouldNotContain("localhost");
        }
    }

    private static async Task<EmailMessage> WaitForEmailAsync(InMemoryEmailSender sender, string email, string category)
    {
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(15))
        {
            var message = sender.Messages.FirstOrDefault(m => m.To == email && m.Category == category);
            if (message is not null)
            {
                return message;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException($"No '{category}' email was delivered to {email}.");
    }
}
