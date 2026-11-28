using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class SessionsTests(ApiFactory factory)
{
    private const string Password = "Sessions-Passw0rd!";
    private const string ChromeWindows =
        "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0 Safari/537.36";
    private const string SafariIphone =
        "Mozilla/5.0 (iPhone; CPU iPhone OS 17_4 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.4 Mobile/15E148 Safari/604.1";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sessions_list_shows_devices_and_flags_the_current_one()
    {
        var (client, _) = await CreateUserWithTwoSessionsAsync();

        var sessions = await GetSessionsAsync(client);

        sessions.Count.ShouldBe(2);
        var current = sessions.Single(s => s.IsCurrent);
        current.DeviceName.ShouldBe("Windows PC");
        current.Browser.ShouldBe("Chrome");
        current.Os.ShouldBe("Windows");
        // The in-memory test server has no remote IP, so the field may legitimately be null here.
        sessions.ShouldContain(s => !s.IsCurrent && s.DeviceName == "iPhone" && s.Browser == "Safari" && s.Os == "iOS");
    }

    [Fact]
    public async Task Revoking_another_session_kills_only_that_session()
    {
        var (client, phone) = await CreateUserWithTwoSessionsAsync();
        var sessions = await GetSessionsAsync(client);
        var other = sessions.Single(s => !s.IsCurrent);

        var revoke = await client.DeleteAsync($"/api/auth/sessions/{other.Id}", Ct);
        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // The phone's refresh cookie is dead; the current client keeps working.
        (await phone.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Revoking_the_current_session_clears_the_cookie()
    {
        var (client, _) = await CreateUserWithTwoSessionsAsync();
        var current = (await GetSessionsAsync(client)).Single(s => s.IsCurrent);

        var revoke = await client.DeleteAsync($"/api/auth/sessions/{current.Id}", Ct);

        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Revoke_all_sessions_logs_out_everywhere()
    {
        var (client, phone) = await CreateUserWithTwoSessionsAsync();

        var revokeAll = await client.DeleteAsync("/api/auth/sessions", Ct);
        revokeAll.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await phone.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Another_users_session_id_is_not_found()
    {
        var (client, _) = await CreateUserWithTwoSessionsAsync();
        var stranger = factory.CreateHttpsClient();
        var token = await RegisterAndLoginAsync(stranger, $"stranger-{Guid.NewGuid():N}@example.com");
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var foreign = (await GetSessionsAsync(client)).Single(s => !s.IsCurrent).Id;
        var revoke = await stranger.DeleteAsync($"/api/auth/sessions/{foreign}", Ct);

        revoke.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Sessions_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/auth/sessions", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.DeleteAsync("/api/auth/sessions", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<(HttpClient Desktop, HttpClient Phone)> CreateUserWithTwoSessionsAsync()
    {
        var email = $"sessions-{Guid.NewGuid():N}@example.com";
        var desktop = factory.CreateHttpsClient();
        desktop.DefaultRequestHeaders.Add("User-Agent", ChromeWindows);
        var token = await RegisterAndLoginAsync(desktop, email);

        var phone = factory.CreateHttpsClient();
        phone.DefaultRequestHeaders.Add("User-Agent", SafariIphone);
        (await phone.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.OK
        );

        desktop.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return (desktop, phone);
    }

    private static async Task<string> RegisterAndLoginAsync(HttpClient client, string email)
    {
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Sessions",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await login.Content.ReadFromJsonAsync<LoginBody>(Ct))!.AccessToken;
    }

    private static async Task<List<SessionItem>> GetSessionsAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/sessions", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<List<SessionItem>>(Ct) ?? [];
    }

    private sealed record LoginBody(string AccessToken);

    private sealed record SessionItem(
        Guid Id,
        string? DeviceName,
        string? Browser,
        string? Os,
        string? Ip,
        DateTimeOffset CreatedAt,
        DateTimeOffset LastUsedAt,
        DateTimeOffset ExpiresAt,
        bool IsCurrent
    );
}
