using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class AuthAndWatchlistTests(ApiFactory factory)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Register_login_me_refresh_logout_flow()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();

        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Alice",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await LoginAsync(client, email);
        login.User.Email.ShouldBe(email);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);
        var me = await client.GetFromJsonAsync<User>("/api/auth/me", Ct);
        me!.DisplayName.ShouldBe("Alice");

        var refresh = await client.PostAsync("/api/auth/refresh", null, Ct);
        refresh.StatusCode.ShouldBe(HttpStatusCode.OK);

        var logout = await client.PostAsync("/api/auth/logout", null, Ct);
        logout.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var afterLogout = await client.PostAsync("/api/auth/refresh", null, Ct);
        afterLogout.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Duplicate_registration_returns_the_same_accepted_response()
    {
        var client = factory.CreateHttpsClient();
        var body = new
        {
            email = UniqueEmail(),
            password = Password,
            displayName = "Bob",
        };

        (await client.PostAsJsonAsync("/api/auth/register", body, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await client.PostAsJsonAsync("/api/auth/register", body, Ct)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Weak_password_returns_field_errors()
    {
        var client = factory.CreateHttpsClient();

        var response = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email = UniqueEmail(),
                password = "short",
                displayName = "Eve",
            },
            Ct
        );

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("password");
    }

    [Fact]
    public async Task Wrong_password_is_unauthorized()
    {
        var client = factory.CreateHttpsClient();
        var email = UniqueEmail();
        await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Carol",
            },
            Ct
        );

        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = "Wrong-pass1" }, Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Watchlist_requires_auth_and_supports_add_and_remove()
    {
        var client = factory.CreateHttpsClient();
        (await client.GetAsync("/api/market/watchlist", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var email = UniqueEmail();
        await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Dan",
            },
            Ct
        );
        var login = await LoginAsync(client, email);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.AccessToken);

        (await client.PutAsync("/api/market/watchlist/bitcoin", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.NoContent
        );
        (await client.PutAsync("/api/market/watchlist/bitcoin", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.NoContent
        );
        (await client.PutAsync("/api/market/watchlist/nope", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var watchlist = await client.GetFromJsonAsync<List<WatchedCoin>>("/api/market/watchlist", Ct);
        watchlist!.ShouldHaveSingleItem().Slug.ShouldBe("bitcoin");

        (await client.DeleteAsync("/api/market/watchlist/bitcoin", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.GetFromJsonAsync<List<WatchedCoin>>("/api/market/watchlist", Ct))!.ShouldBeEmpty();
    }

    private static async Task<AuthResponse> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<AuthResponse>(Ct))!;
    }

    private static string UniqueEmail() => $"user-{Guid.NewGuid():N}@example.com";

    private sealed record User(Guid Id, string Email, string DisplayName);

    private sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt, User User);

    private sealed record WatchedCoin(string Slug);
}
