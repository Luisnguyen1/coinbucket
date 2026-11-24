using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class SecurityHardeningTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Five_wrong_passwords_lock_the_account_and_send_an_email()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            var wrong = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong-pass1" }, Ct);
            wrong.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var locked = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        locked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await locked.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.LockedOut");

        await WaitForEmailAsync(email, "account-locked");
    }

    [Fact]
    public async Task Duplicate_registration_returns_the_same_response_and_emails_the_owner()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        var body = new
        {
            email,
            password = Password,
            displayName = "Eve",
        };

        var first = await client.PostAsJsonAsync("/api/auth/register", body, Ct);
        var second = await client.PostAsJsonAsync("/api/auth/register", body, Ct);

        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        second.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await second.Content.ReadAsStringAsync(Ct)).ShouldBe(await first.Content.ReadAsStringAsync(Ct));

        await WaitForEmailAsync(email, "account-exists");
    }

    [Fact]
    public async Task Per_account_throttle_blocks_after_the_configured_limit()
    {
        using var scope = factory.Services.CreateScope();
        var throttle = scope.ServiceProvider.GetRequiredService<IAuthThrottle>();
        var subject = UniqueEmail();

        for (var attempt = 0; attempt < 20; attempt++)
        {
            (await throttle.HitAsync("login", subject, Ct)).IsAllowed.ShouldBeTrue();
        }

        (await throttle.HitAsync("login", subject, Ct)).IsAllowed.ShouldBeFalse();
    }

    private static async Task RegisterAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Alice",
            },
            Ct
        );
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    private async Task WaitForEmailAsync(string email, string category)
    {
        var sender = factory.Services.GetRequiredService<InMemoryEmailSender>();
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            if (sender.Messages.Any(m => m.To == email && m.Category == category))
            {
                return;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException($"No '{category}' email was delivered to {email}.");
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";
}
