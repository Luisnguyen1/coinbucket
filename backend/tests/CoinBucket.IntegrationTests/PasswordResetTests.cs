using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions.Email;
using CoinBucket.BuildingBlocks.Infrastructure.Email;
using CoinBucket.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class PasswordResetTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private const string NewPassword = "Ev3nBetterSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Forgot_password_returns_the_same_response_for_known_and_unknown_emails()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        var known = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct);
        var unknown = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email = UniqueEmail() }, Ct);

        known.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        unknown.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await known.Content.ReadAsStringAsync(Ct)).ShouldBe(await unknown.Content.ReadAsStringAsync(Ct));

        await WaitForEmailAsync(email, "reset-password");
    }

    [Fact]
    public async Task Reset_password_revokes_sessions_and_confirms_email_and_spends_the_token()
    {
        var owner = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(owner, email);

        var otherSession = factory.CreateHttpsClient();
        var login = await LoginAsync(otherSession, email, Password);

        var forgot = await owner.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct);
        forgot.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var message = await WaitForEmailAsync(email, "reset-password");
        var query = ParseQuery(new Uri(ExtractLink(message.TextBody)).Query);

        var reset = await owner.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = query["uid"],
                token = query["token"],
                newPassword = NewPassword,
            },
            Ct
        );
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Every refresh token issued before the reset is revoked.
        var staleRefresh = await otherSession.PostAsync("/api/auth/refresh", null, Ct);
        staleRefresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        await WaitForEmailAsync(email, "password-changed");

        var freshLogin = await LoginAsync(factory.CreateHttpsClient(), email, NewPassword);
        freshLogin.User.EmailVerified.ShouldBeTrue();
        login.User.EmailVerified.ShouldBeFalse();

        // The token is single use: the security stamp changed, so replaying it fails.
        var replay = await owner.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = query["uid"],
                token = query["token"],
                newPassword = "AnotherSecret1",
            },
            Ct
        );
        replay.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await replay.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.InvalidResetToken");
    }

    [Fact]
    public async Task Reset_password_unlocks_a_locked_out_account()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        for (var attempt = 0; attempt < 5; attempt++)
        {
            (
                await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong-pass1" }, Ct)
            ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }

        var locked = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        locked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await ResetViaEmailAsync(client, email);

        var login = await LoginAsync(client, email, NewPassword);
        login.AccessToken.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Reset_password_with_a_bogus_token_returns_bad_request()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = Guid.NewGuid(),
                token = "not-a-token",
                newPassword = NewPassword,
            },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.InvalidResetToken");
    }

    [Fact]
    public async Task Forgot_password_stops_sending_after_the_account_limit()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            var response = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }

        await WaitForEmailAsync(email, "reset-password");
        await Task.Delay(500, Ct);

        var sender = factory.Services.GetRequiredService<InMemoryEmailSender>();
        sender.Messages.Count(m => m.To == email && m.Category == "reset-password").ShouldBe(3);
    }

    [Fact]
    public async Task Change_password_requires_a_session()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/account/password",
            new { currentPassword = Password, newPassword = NewPassword },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Change_password_with_the_wrong_current_password_returns_bad_request()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);
        var login = await LoginAsync(client, email, Password);
        Authorize(client, login.AccessToken);

        var response = await client.PostAsJsonAsync(
            "/api/account/password",
            new { currentPassword = "Wrong-pass1", newPassword = NewPassword },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.InvalidPassword");
    }

    [Fact]
    public async Task Change_password_revokes_other_sessions_but_keeps_the_caller_signed_in()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email);

        var otherSession = factory.CreateHttpsClient();
        await LoginAsync(otherSession, email, Password);

        var login = await LoginAsync(client, email, Password);
        Authorize(client, login.AccessToken);

        var change = await client.PostAsJsonAsync(
            "/api/account/password",
            new { currentPassword = Password, newPassword = NewPassword },
            Ct
        );
        change.StatusCode.ShouldBe(HttpStatusCode.OK);

        // The other session is gone; the caller received a replacement refresh token cookie.
        (await otherSession.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var currentRefresh = await client.PostAsync("/api/auth/refresh", null, Ct);
        currentRefresh.StatusCode.ShouldBe(HttpStatusCode.OK);

        await WaitForEmailAsync(email, "password-changed");
    }

    private async Task ResetViaEmailAsync(HttpClient client, string email)
    {
        var forgot = await client.PostAsJsonAsync("/api/auth/forgot-password", new { email }, Ct);
        forgot.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var message = await WaitForEmailAsync(email, "reset-password");
        var query = ParseQuery(new Uri(ExtractLink(message.TextBody)).Query);

        var reset = await client.PostAsJsonAsync(
            "/api/auth/reset-password",
            new
            {
                userId = query["uid"],
                token = query["token"],
                newPassword = NewPassword,
            },
            Ct
        );
        reset.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string email) =>
        client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Alice",
            },
            Ct
        );

    private static async Task<AuthResponse> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    private static void Authorize(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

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

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private sealed record User(Guid Id, string Email, string DisplayName, bool EmailVerified);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, User User);
}
