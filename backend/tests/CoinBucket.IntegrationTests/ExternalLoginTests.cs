using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class ExternalLoginTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private const string Frontend = "http://localhost:5173";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Providers_lists_google_when_enabled()
    {
        var client = Client();

        var providers = await client.GetFromJsonAsync<string[]>("/api/auth/providers", Ct);

        providers.ShouldBe(["google"]);
    }

    [Fact]
    public async Task New_google_user_is_created_and_signed_in_without_tokens_in_the_url()
    {
        var client = Client();
        var email = UniqueEmail();
        var sub = UniqueSub();

        var challenge = await ChallengeAsync(
            client,
            "mode=login&returnUrl=/settings/profile",
            sub,
            email,
            "Alice Google"
        );
        var complete = await CompleteAsync(client, challenge);

        RedirectLocation(complete).ShouldBe($"{Frontend}/auth/callback?returnUrl=%2Fsettings%2Fprofile");
        // The external cookie must be gone once the session exists.
        SetCookies(complete).ShouldContain(cookie => cookie.StartsWith("cb_ext=", StringComparison.Ordinal));

        var session = await RefreshAsync(client);
        session.User.Email.ShouldBe(email);
        session.User.EmailConfirmed.ShouldBeTrue();
        session.User.DisplayName.ShouldBe("Alice Google");
    }

    [Fact]
    public async Task Existing_email_is_not_taken_over_by_google()
    {
        var client = Client();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Bob");

        var challenge = await ChallengeAsync(client, "mode=login", UniqueSub(), email);
        var complete = await CompleteAsync(client, challenge);

        RedirectLocation(complete).ShouldBe($"{Frontend}/auth/callback?error=Identity.ExternalAccountNotLinked");
        (await client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Unverified_provider_email_cannot_create_an_account()
    {
        var client = Client();

        var challenge = await ChallengeAsync(client, "mode=login", UniqueSub(), UniqueEmail(), verified: false);
        var complete = await CompleteAsync(client, challenge);

        RedirectLocation(complete).ShouldBe($"{Frontend}/auth/callback?error=Identity.ExternalEmailNotVerified");
        (await client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Linked_user_can_then_sign_in_with_google()
    {
        var client = Client();
        var email = UniqueEmail();
        var sub = UniqueSub();
        await RegisterAsync(client, email, "Carol");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        var ticket = await CreateLinkTicketAsync(client);
        var link = await CompleteAsync(
            client,
            await ChallengeAsync(client, $"mode=link&ticket={Uri.EscapeDataString(ticket)}", sub, email)
        );

        RedirectLocation(link).ShouldBe($"{Frontend}/auth/callback?returnUrl=%2F");
        (await client.GetFromJsonAsync<ExternalLogin[]>("/api/account/external-logins", Ct))!
            .ShouldHaveSingleItem()
            .Provider.ShouldBe("Google");

        // A second browser signs in with Google only.
        var googleClient = Client();
        var google = await CompleteAsync(googleClient, await ChallengeAsync(googleClient, "mode=login", sub, email));

        RedirectLocation(google).ShouldBe($"{Frontend}/auth/callback?returnUrl=%2F");
        (await RefreshAsync(googleClient)).User.Id.ShouldBe(login.User.Id);
    }

    [Fact]
    public async Task Google_identity_already_linked_to_another_user_is_a_conflict()
    {
        var sub = UniqueSub();
        var firstEmail = UniqueEmail();
        var firstClient = Client();
        await RegisterAsync(firstClient, firstEmail, "First");
        Authorize(firstClient, (await LoginAsync(firstClient, firstEmail)).AccessToken);
        await CompleteAsync(
            firstClient,
            await ChallengeAsync(
                firstClient,
                $"mode=link&ticket={Uri.EscapeDataString(await CreateLinkTicketAsync(firstClient))}",
                sub,
                firstEmail
            )
        );

        var secondEmail = UniqueEmail();
        var secondClient = Client();
        await RegisterAsync(secondClient, secondEmail, "Second");
        Authorize(secondClient, (await LoginAsync(secondClient, secondEmail)).AccessToken);

        var conflict = await CompleteAsync(
            secondClient,
            await ChallengeAsync(
                secondClient,
                $"mode=link&ticket={Uri.EscapeDataString(await CreateLinkTicketAsync(secondClient))}",
                sub,
                secondEmail
            )
        );

        RedirectLocation(conflict).ShouldBe($"{Frontend}/auth/callback?error=Identity.ExternalLoginAlreadyLinked");
    }

    [Fact]
    public async Task Link_ticket_is_single_use()
    {
        var client = Client();
        var email = UniqueEmail();
        var sub = UniqueSub();
        await RegisterAsync(client, email, "Dana");
        Authorize(client, (await LoginAsync(client, email)).AccessToken);

        var ticket = await CreateLinkTicketAsync(client);
        await CompleteAsync(client, await ChallengeAsync(client, $"mode=link&ticket={ticket}", sub, email));

        var replay = await CompleteAsync(
            client,
            await ChallengeAsync(client, $"mode=link&ticket={ticket}", UniqueSub(), email)
        );

        RedirectLocation(replay).ShouldBe($"{Frontend}/auth/callback?error=Identity.InvalidLinkTicket");
    }

    [Fact]
    public async Task Google_only_account_cannot_unlink_its_last_method()
    {
        var client = Client();
        var email = UniqueEmail();
        var session = await SignInWithGoogleAsync(client, UniqueSub(), email);
        Authorize(client, session.AccessToken);

        var response = await client.DeleteAsync("/api/account/external-logins/google", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("Identity.CannotRemoveLastLoginMethod");
    }

    [Fact]
    public async Task Account_with_a_password_can_unlink_google()
    {
        var client = Client();
        var email = UniqueEmail();
        var sub = UniqueSub();
        await RegisterAsync(client, email, "Eve");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);
        await CompleteAsync(
            client,
            await ChallengeAsync(
                client,
                $"mode=link&ticket={Uri.EscapeDataString(await CreateLinkTicketAsync(client))}",
                sub,
                email
            )
        );

        var response = await client.DeleteAsync("/api/account/external-logins/google", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<ExternalLogin[]>("/api/account/external-logins", Ct)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Return_url_cannot_leave_the_site()
    {
        var client = Client();

        var complete = await CompleteAsync(
            client,
            await ChallengeAsync(
                client,
                $"mode=login&returnUrl={Uri.EscapeDataString("https://evil.example/steal")}",
                UniqueSub(),
                UniqueEmail()
            )
        );

        RedirectLocation(complete).ShouldBe($"{Frontend}/auth/callback?returnUrl=%2F");
    }

    [Fact]
    public async Task Completing_without_a_provider_identity_redirects_an_error()
    {
        var client = Client();

        var response = await client.GetAsync("/api/auth/external/google/complete", Ct);

        RedirectLocation(response).ShouldBe($"{Frontend}/auth/callback?error=Identity.ExternalLoginFailed");
    }

    [Fact]
    public async Task Invalid_mode_is_rejected_before_redirecting_to_google()
    {
        var client = Client();

        var response = await client.GetAsync("/api/auth/external/google?mode=steal", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    private HttpClient Client() =>
        factory.CreateClient(
            new WebApplicationFactoryClientOptions
            {
                BaseAddress = new Uri("https://localhost"),
                AllowAutoRedirect = false,
            }
        );

    private async Task<AuthResponse> SignInWithGoogleAsync(HttpClient client, string sub, string email)
    {
        var challenge = await ChallengeAsync(client, "mode=login", sub, email);
        var complete = await CompleteAsync(client, challenge);
        RedirectLocation(complete).ShouldBe($"{Frontend}/auth/callback?returnUrl=%2F");
        return await RefreshAsync(client);
    }

    private static async Task<HttpResponseMessage> ChallengeAsync(
        HttpClient client,
        string query,
        string sub,
        string email,
        string? name = null,
        bool? verified = null
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"/api/auth/external/google?{query}");
        request.Headers.Add(FakeGoogleHandler.SubHeader, sub);
        request.Headers.Add(FakeGoogleHandler.EmailHeader, email);
        if (name is not null)
        {
            request.Headers.Add(FakeGoogleHandler.NameHeader, name);
        }

        if (verified is not null)
        {
            request.Headers.Add(FakeGoogleHandler.VerifiedHeader, verified.Value ? "true" : "false");
        }

        return await client.SendAsync(request, Ct);
    }

    private static async Task<HttpResponseMessage> CompleteAsync(HttpClient client, HttpResponseMessage challenge)
    {
        challenge.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        var location = challenge.Headers.Location!;
        location.OriginalString.ShouldEndWith("/api/auth/external/google/complete");
        return await client.GetAsync(location, Ct);
    }

    private static string RedirectLocation(HttpResponseMessage response)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        return response.Headers.Location!.ToString();
    }

    private static IEnumerable<string> SetCookies(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values) ? values : [];

    private static async Task<string> CreateLinkTicketAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/account/external-logins/google/link-ticket", null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<TicketResponse>(Ct))!.Ticket;
    }

    private static async Task<AuthResponse> RefreshAsync(HttpClient client)
    {
        var response = await client.PostAsync("/api/auth/refresh", null, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    private static async Task RegisterAsync(HttpClient client, string email, string displayName) =>
        (
            await client.PostAsJsonAsync(
                "/api/auth/register",
                new
                {
                    email,
                    password = Password,
                    displayName,
                },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Accepted);

    private static async Task<AuthResponse> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    private static void Authorize(HttpClient client, string accessToken) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

    private static string UniqueEmail() => $"google-{Guid.NewGuid():N}@example.com";

    private static string UniqueSub() => $"google-sub-{Guid.NewGuid():N}";

    private sealed record TicketResponse(string Ticket, DateTimeOffset ExpiresAt);

    private sealed record ExternalLogin(string Provider, string DisplayName);

    private sealed record User(Guid Id, string Email, string DisplayName, bool EmailConfirmed);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, User User);
}
