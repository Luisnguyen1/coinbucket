using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class EmailVerificationTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_sends_link_and_verify_updates_me_and_token()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();

        (await RegisterAsync(client, email)).StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var message = await WaitForEmailAsync(email, "verify-email");
        var link = ExtractLink(message.TextBody);
        var query = ParseQuery(new Uri(link).Query);

        query["userId"].ShouldNotBeNullOrWhiteSpace();
        query["token"].ShouldNotBeNullOrWhiteSpace();

        var verify = await client.PostAsJsonAsync(
            "/api/auth/verify-email",
            new { userId = query["userId"], token = query["token"] },
            Ct
        );
        verify.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var login = await LoginAsync(client, email);
        login.User.EmailVerified.ShouldBeTrue();

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var me = await client.GetFromJsonAsync<User>("/api/auth/me", Ct);
        me!.EmailVerified.ShouldBeTrue();

        var claims = DecodePayload(login.AccessToken);
        claims.GetProperty("email_verified").GetString().ShouldBe("true");

        var resend = await client.PostAsync("/api/auth/verify-email/resend", null, Ct);
        resend.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Invalid_verification_token_returns_bad_request()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/verify-email",
            new { userId = Guid.NewGuid(), token = "not-a-token" },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.InvalidVerificationToken");
    }

    [Fact]
    public async Task Resending_twice_within_a_minute_is_rate_limited()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);
        var login = await LoginAsync(client, email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        (await client.PostAsync("/api/auth/verify-email/resend", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Accepted
        );

        var limited = await client.PostAsync("/api/auth/verify-email/resend", null, Ct);
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await limited.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.TooManyRequests");
    }

    private async Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email) =>
        await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Alice",
            },
            Ct
        );

    private async Task<AuthResponse> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    private async Task<EmailMessage> WaitForEmailAsync(string email, string category)
    {
        var sender = factory.Services.GetRequiredService<InMemoryEmailSender>();
        var timeout = Stopwatch.StartNew();
        while (timeout.Elapsed < TimeSpan.FromSeconds(10))
        {
            var message = sender.Messages.LastOrDefault(m => m.To == email && m.Category == category);
            if (message is not null)
            {
                return message;
            }

            await Task.Delay(50, Ct);
        }

        throw new TimeoutException($"No '{category}' email was delivered to {email}.");
    }

    private static string ExtractLink(string text)
    {
        var start = text.IndexOf("http", StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0);
        var end = text.IndexOf('\n', start);
        return (end < 0 ? text[start..] : text[start..end]).Trim();
    }

    private static Dictionary<string, string> ParseQuery(string query) =>
        query
            .TrimStart('?')
            .Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => part.Split('=', 2))
            .ToDictionary(pair => Uri.UnescapeDataString(pair[0]), pair => Uri.UnescapeDataString(pair[1]));

    private static JsonElement DecodePayload(string jwt)
    {
        var payload = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        payload = payload.PadRight(payload.Length + (4 - payload.Length % 4) % 4, '=');
        return JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(payload))).RootElement;
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private sealed record User(Guid Id, string Email, string DisplayName, bool EmailVerified);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, User User);
}
