using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Identity;

[Collection(ApiCollection.Name)]
public class LoginHistoryTests(ApiFactory factory)
{
    private const string Password = "History-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Login_history_records_successes_and_failures_with_reasons()
    {
        var client = factory.CreateHttpsClient();
        var email = $"history-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "History",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        (
            await client.PostAsJsonAsync("/api/auth/login", new { email, password = "wrong-password" }, Ct)
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var token = (await login.Content.ReadFromJsonAsync<LoginBody>(Ct))!.AccessToken;

        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var history = await client.GetAsync("/api/auth/login-history?page=1&pageSize=20", Ct);
        history.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = (await history.Content.ReadFromJsonAsync<HistoryPage>(Ct))!;

        page.TotalCount.ShouldBeGreaterThanOrEqualTo(2);
        page.Items.ShouldContain(a => a.Success && a.FailureReason == null);
        page.Items.ShouldContain(a => !a.Success && a.FailureReason == "invalid_credentials");
        page.Items.ShouldAllBe(a => a.Email == email);
        // Newest first.
        page.Items[0].At.ShouldBeGreaterThanOrEqualTo(page.Items[^1].At);
    }

    [Fact]
    public async Task Login_history_requires_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/auth/login-history", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Anti_phishing_code_requires_the_password_and_valid_length()
    {
        var client = factory.CreateHttpsClient();
        var email = $"antiphish-{Guid.NewGuid():N}@example.com";
        var token = await RegisterAndLoginAsync(client, email);

        var tooShort = await PutAsync(client, token, new { code = "abc", password = Password });
        tooShort.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var wrongPassword = await PutAsync(client, token, new { code = "coffee123", password = "nope" });
        wrongPassword.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var set = await PutAsync(client, token, new { code = "coffee123", password = Password });
        set.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var anonymous = await client.PutAsJsonAsync("/api/auth/anti-phishing", new { code = "x", password = "y" }, Ct);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private static async Task<string> RegisterAndLoginAsync(HttpClient client, string email)
    {
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "History",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await login.Content.ReadFromJsonAsync<LoginBody>(Ct))!.AccessToken;
    }

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string accessToken, object body)
    {
        var request = new HttpRequestMessage(HttpMethod.Put, "/api/auth/anti-phishing")
        {
            Content = JsonContent.Create(body),
        };
        request.Headers.Authorization = new("Bearer", accessToken);
        return client.SendAsync(request, Ct);
    }

    private sealed record LoginBody(string AccessToken);

    private sealed record HistoryPage(IReadOnlyList<HistoryItem> Items, int Page, int PageSize, int TotalCount);

    private sealed record HistoryItem(
        Guid Id,
        DateTimeOffset At,
        string Email,
        string? Ip,
        string? DeviceName,
        string? Browser,
        string? Os,
        bool Success,
        string? FailureReason
    );
}
