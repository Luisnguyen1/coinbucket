using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class ProfileEndpointsTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Get_profile_requires_authentication()
    {
        var client = factory.CreateHttpsClient();
        (await client.GetAsync("/api/auth/profile", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Get_profile_returns_vietnamese_first_defaults()
    {
        var client = await AuthenticatedClientAsync();

        var profile = await client.GetFromJsonAsync<Profile>("/api/auth/profile", Ct);

        profile!.DisplayName.ShouldBe("Pat");
        profile.PreferredCurrency.ShouldBe("usd");
        profile.Language.ShouldBe("vi");
        profile.Theme.ShouldBe("system");
        profile.TimeZone.ShouldBe("UTC");
        profile.EmailConfirmed.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_profile_persists_all_preferences()
    {
        var client = await AuthenticatedClientAsync();

        var update = await client.PutAsJsonAsync(
            "/api/auth/profile",
            new
            {
                displayName = "Patricia",
                preferredCurrency = "vnd",
                language = "en",
                theme = "dark",
                timeZone = "Asia/Ho_Chi_Minh",
            },
            Ct
        );
        update.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await update.Content.ReadFromJsonAsync<Profile>(Ct)).ShouldNotBeNull();

        var profile = await client.GetFromJsonAsync<Profile>("/api/auth/profile", Ct);
        profile!.DisplayName.ShouldBe("Patricia");
        profile.PreferredCurrency.ShouldBe("vnd");
        profile.Language.ShouldBe("en");
        profile.Theme.ShouldBe("dark");
        profile.TimeZone.ShouldBe("Asia/Ho_Chi_Minh");
    }

    [Fact]
    public async Task Update_profile_with_unknown_currency_is_rejected()
    {
        var client = await AuthenticatedClientAsync();

        var update = await client.PutAsJsonAsync(
            "/api/auth/profile",
            new
            {
                displayName = "Pat",
                preferredCurrency = "jpy",
                language = "vi",
                theme = "system",
                timeZone = "UTC",
            },
            Ct
        );
        update.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await update.Content.ReadAsStringAsync(Ct)).ShouldContain("preferredCurrency");
    }

    private async Task<HttpClient> AuthenticatedClientAsync()
    {
        var client = factory.CreateHttpsClient();
        var email = $"profile-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Pat",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = (await login.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
        return client;
    }

    private sealed record Profile(
        string Email,
        bool EmailConfirmed,
        string DisplayName,
        string PreferredCurrency,
        string Language,
        string Theme,
        string TimeZone,
        DateTimeOffset CreatedAt
    );

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);
}
