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
        var user = await CreateUserWithTwoSessionsAsync();

        var sessions = await GetSessionsAsync(user.Desktop.Client);

        sessions.Count.ShouldBe(2);
        var current = sessions.Single(s => s.IsCurrent);
        current.DeviceName!.ShouldContain("Chrome");
        current.DeviceName!.ShouldContain("Windows");
        current.DeviceType.ShouldBe("Desktop");
        // The in-memory test server has no remote IP, so the field may legitimately be null here.
        sessions.ShouldContain(s =>
            !s.IsCurrent && s.DeviceName != null && s.DeviceName.Contains("Safari") && s.DeviceType == "Mobile"
        );
    }

    [Fact]
    public async Task Revoking_another_session_rejects_its_access_token_immediately_and_kills_only_that_session()
    {
        var user = await CreateUserWithTwoSessionsAsync();
        var sessions = await GetSessionsAsync(user.Desktop.Client);
        var other = sessions.Single(s => !s.IsCurrent);

        var revoke = await user.Desktop.Client.DeleteAsync($"/api/account/sessions/{other.Id}", Ct);
        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // The revoked session's access token is rejected even though the JWT has not expired yet.
        user.Phone.Client.DefaultRequestHeaders.Authorization = new("Bearer", user.Phone.AccessToken);
        (await user.Phone.Client.GetAsync("/api/account/sessions", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );

        // Its refresh token is dead; the current client keeps working.
        (await user.Phone.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (await user.Desktop.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Revoking_the_current_session_clears_the_cookie_and_rejects_its_access_token()
    {
        var user = await CreateUserWithTwoSessionsAsync();
        var current = (await GetSessionsAsync(user.Desktop.Client)).Single(s => s.IsCurrent);

        var revoke = await user.Desktop.Client.DeleteAsync($"/api/account/sessions/{current.Id}", Ct);

        revoke.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await user.Desktop.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (await user.Desktop.Client.GetAsync("/api/account/sessions", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task Revoke_all_without_current_keeps_the_current_session()
    {
        var user = await CreateUserWithTwoSessionsAsync();

        var revokeAll = await user.Desktop.Client.PostAsJsonAsync(
            "/api/account/sessions/revoke-all",
            new { includeCurrent = false },
            Ct
        );
        revokeAll.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await user.Desktop.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await user.Phone.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );

        var remaining = await GetSessionsAsync(user.Desktop.Client);
        remaining.Count.ShouldBe(1);
        remaining.Single().IsCurrent.ShouldBeTrue();
    }

    [Fact]
    public async Task Revoke_all_including_current_logs_out_everywhere()
    {
        var user = await CreateUserWithTwoSessionsAsync();

        var revokeAll = await user.Desktop.Client.PostAsJsonAsync(
            "/api/account/sessions/revoke-all",
            new { includeCurrent = true },
            Ct
        );
        revokeAll.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        (await user.Desktop.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (await user.Phone.Client.PostAsync("/api/auth/refresh", null, Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (await user.Desktop.Client.GetAsync("/api/account/sessions", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
    }

    [Fact]
    public async Task Another_users_session_id_is_not_found()
    {
        var user = await CreateUserWithTwoSessionsAsync();
        var stranger = factory.CreateHttpsClient();
        var token = await RegisterAndLoginAsync(stranger, $"stranger-{Guid.NewGuid():N}@example.com");
        stranger.DefaultRequestHeaders.Authorization = new("Bearer", token);

        var foreign = (await GetSessionsAsync(user.Desktop.Client)).Single(s => !s.IsCurrent).Id;
        var revoke = await stranger.DeleteAsync($"/api/account/sessions/{foreign}", Ct);

        revoke.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Sessions_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/account/sessions", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.DeleteAsync($"/api/account/sessions/{Guid.NewGuid()}", Ct)).StatusCode.ShouldBe(
            HttpStatusCode.Unauthorized
        );
        (
            await client.PostAsJsonAsync("/api/account/sessions/revoke-all", new { includeCurrent = true }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<TestUser> CreateUserWithTwoSessionsAsync()
    {
        var email = $"sessions-{Guid.NewGuid():N}@example.com";
        var desktop = factory.CreateHttpsClient();
        desktop.DefaultRequestHeaders.Add("User-Agent", ChromeWindows);
        var desktopToken = await RegisterAndLoginAsync(desktop, email);

        var phone = factory.CreateHttpsClient();
        phone.DefaultRequestHeaders.Add("User-Agent", SafariIphone);
        var phoneLogin = await phone.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        phoneLogin.StatusCode.ShouldBe(HttpStatusCode.OK);
        var phoneToken = (await phoneLogin.Content.ReadFromJsonAsync<LoginBody>(Ct))!.AccessToken;

        desktop.DefaultRequestHeaders.Authorization = new("Bearer", desktopToken);
        return new TestUser(new TestClient(desktop, desktopToken), new TestClient(phone, phoneToken));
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
        var response = await client.GetAsync("/api/account/sessions", Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return await response.Content.ReadFromJsonAsync<List<SessionItem>>(Ct) ?? [];
    }

    private sealed record TestUser(TestClient Desktop, TestClient Phone);

    private sealed record TestClient(HttpClient Client, string AccessToken);

    private sealed record LoginBody(string AccessToken);

    private sealed record SessionItem(
        Guid Id,
        string? DeviceName,
        string DeviceType,
        string? IpAddress,
        string? Country,
        string? City,
        DateTimeOffset CreatedAt,
        DateTimeOffset LastSeenAt,
        bool IsCurrent
    );
}
