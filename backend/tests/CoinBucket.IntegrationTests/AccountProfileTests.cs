using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AccountProfileTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Account_endpoints_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/account/profile", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PutAsJsonAsync("/api/account/profile", new { displayName = "Eve" }, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (
            await client.PutAsJsonAsync(
                "/api/account/preferences",
                new
                {
                    currency = "USD",
                    theme = "dark",
                    timeZone = "UTC",
                },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Saved_preferences_are_returned_by_the_next_login()
    {
        var firstClient = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(firstClient, email, "Alice");
        var login = await LoginAsync(firstClient, email);
        Authorize(firstClient, login.AccessToken);

        var update = await firstClient.PutAsJsonAsync(
            "/api/account/preferences",
            new
            {
                currency = "VND",
                theme = "dark",
                timeZone = "Asia/Ho_Chi_Minh",
            },
            Ct
        );

        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        var saved = (await update.Content.ReadFromJsonAsync<Preferences>(Ct))!;
        saved.ShouldBe(new Preferences("VND", "dark", "Asia/Ho_Chi_Minh"));

        // A different browser: a new client with no state, only the credentials.
        var secondClient = factory.CreateHttpsClient();
        var secondLogin = await LoginAsync(secondClient, email);

        secondLogin.User.Preferences.ShouldBe(new Preferences("VND", "dark", "Asia/Ho_Chi_Minh"));
    }

    [Fact]
    public async Task Profile_returns_the_stored_preferences_and_creation_date()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Alice");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        var profile = await client.GetFromJsonAsync<Profile>("/api/account/profile", Ct);

        profile!.Id.ShouldBe(login.User.Id);
        profile.Email.ShouldBe(email);
        profile.DisplayName.ShouldBe("Alice");
        profile.CreatedAt.ShouldNotBe(default);
        profile.Preferences.ShouldBe(new Preferences("USD", "system", "UTC"));
    }

    [Fact]
    public async Task Update_profile_trims_the_display_name()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Alice");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        var update = await client.PutAsJsonAsync("/api/account/profile", new { displayName = "  Alice Cooper  " }, Ct);

        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await update.Content.ReadFromJsonAsync<Profile>(Ct))!.DisplayName.ShouldBe("Alice Cooper");
        (await client.GetFromJsonAsync<Profile>("/api/account/profile", Ct))!.DisplayName.ShouldBe("Alice Cooper");
    }

    [Fact]
    public async Task Invalid_profile_values_return_field_errors()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Alice");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        var blank = await client.PutAsJsonAsync("/api/account/profile", new { displayName = "   " }, Ct);
        blank.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await blank.Content.ReadAsStringAsync(Ct)).ShouldContain("displayName");

        var controlCharacters = await client.PutAsJsonAsync(
            "/api/account/profile",
            new { displayName = "Bad\u0007Name" },
            Ct
        );
        controlCharacters.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await controlCharacters.Content.ReadAsStringAsync(Ct)).ShouldContain("displayName");

        var tooLong = await client.PutAsJsonAsync(
            "/api/account/profile",
            new { displayName = new string('a', 65) },
            Ct
        );
        tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await tooLong.Content.ReadAsStringAsync(Ct)).ShouldContain("displayName");
    }

    [Fact]
    public async Task Invalid_preferences_return_field_errors()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Alice");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        var badTimeZone = await PutPreferencesAsync(client, "USD", "system", "Mars/Olympus");
        badTimeZone.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badTimeZone.Content.ReadAsStringAsync(Ct)).ShouldContain("timeZone");

        var badCurrency = await PutPreferencesAsync(client, "GBP", "system", "UTC");
        badCurrency.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badCurrency.Content.ReadAsStringAsync(Ct)).ShouldContain("currency");

        var badTheme = await PutPreferencesAsync(client, "USD", "neon", "UTC");
        badTheme.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badTheme.Content.ReadAsStringAsync(Ct)).ShouldContain("theme");
    }

    [Fact]
    public async Task Preferences_only_change_for_the_signed_in_user()
    {
        var client = factory.CreateHttpsClient();
        var aliceEmail = UniqueEmail();
        var bobEmail = UniqueEmail();
        await RegisterAsync(client, aliceEmail, "Alice");
        await RegisterAsync(client, bobEmail, "Bob");

        var alice = await LoginAsync(client, aliceEmail);
        Authorize(client, alice.AccessToken);
        (await PutPreferencesAsync(client, "EUR", "light", "Europe/Berlin")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var bob = await LoginAsync(client, bobEmail);
        Authorize(client, bob.AccessToken);
        (await client.GetFromJsonAsync<Profile>("/api/account/profile", Ct))!.Preferences.ShouldBe(
            new Preferences("USD", "system", "UTC")
        );
        (await PutPreferencesAsync(client, "USD", "system", "UTC")).StatusCode.ShouldBe(HttpStatusCode.OK);

        Authorize(client, alice.AccessToken);
        (await client.GetFromJsonAsync<Profile>("/api/account/profile", Ct))!.Preferences.ShouldBe(
            new Preferences("EUR", "light", "Europe/Berlin")
        );
    }

    [Fact]
    public async Task Currency_and_theme_are_normalised_to_the_stored_form()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Alice");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        var update = await PutPreferencesAsync(client, " vnd ", "DARK", "Asia/Ho_Chi_Minh");

        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await update.Content.ReadFromJsonAsync<Preferences>(Ct))!.ShouldBe(
            new Preferences("VND", "dark", "Asia/Ho_Chi_Minh")
        );
    }

    [Fact]
    public async Task Theme_can_be_switched_back_to_system()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await RegisterAsync(client, email, "Alice");
        var login = await LoginAsync(client, email);
        Authorize(client, login.AccessToken);

        (await PutPreferencesAsync(client, "USD", "dark", "UTC")).StatusCode.ShouldBe(HttpStatusCode.OK);

        var backToSystem = await PutPreferencesAsync(client, "USD", "system", "UTC");

        backToSystem.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await backToSystem.Content.ReadFromJsonAsync<Preferences>(Ct))!.Theme.ShouldBe("system");
        (await client.GetFromJsonAsync<Profile>("/api/account/profile", Ct))!.Preferences.Theme.ShouldBe("system");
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

    private static Task<HttpResponseMessage> PutPreferencesAsync(
        HttpClient client,
        string currency,
        string theme,
        string timeZone
    ) =>
        client.PutAsJsonAsync(
            "/api/account/preferences",
            new
            {
                currency,
                theme,
                timeZone,
            },
            Ct
        );

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private sealed record Preferences(string Currency, string Theme, string TimeZone);

    private sealed record User(Guid Id, string Email, string DisplayName, bool EmailVerified, Preferences Preferences);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, User User);

    private sealed record Profile(
        Guid Id,
        string Email,
        string DisplayName,
        bool EmailVerified,
        DateTimeOffset CreatedAt,
        Preferences Preferences
    );
}
