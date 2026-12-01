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
    public async Task Login_history_returns_recent_attempts_for_current_user()
    {
        var client = factory.CreateHttpsClient();
        var email = $"history-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new { email, password = Password, displayName = "History" },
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
        var history = await client.GetAsync("/api/account/login-history?page=1&pageSize=20", Ct);
        history.StatusCode.ShouldBe(HttpStatusCode.OK);
        var page = (await history.Content.ReadFromJsonAsync<HistoryPage>(Ct))!;

        page.TotalCount.ShouldBeGreaterThanOrEqualTo(2);
        page.Items.ShouldContain(a => a.Succeeded && a.FailureReason == null && a.Method == "Password");
        page.Items.ShouldContain(a => !a.Succeeded && a.FailureReason == "InvalidPassword");
        page.Items[0].OccurredAt.ShouldBeGreaterThanOrEqualTo(page.Items[^1].OccurredAt);
    }

    [Fact]
    public async Task Login_history_requires_authentication()
    {
        var client = factory.CreateHttpsClient();
        (await client.GetAsync("/api/account/login-history", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Not_me_endpoint_always_returns_204()
    {
        var client = factory.CreateHttpsClient();
        var response = await client.PostAsJsonAsync("/api/auth/not-me", new { token = "invalid-token" }, Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    private sealed record LoginBody(string AccessToken);

    private sealed record HistoryPage(IReadOnlyList<HistoryItem> Items, int Page, int PageSize, int TotalCount);

    private sealed record HistoryItem(
        DateTimeOffset OccurredAt,
        bool Succeeded,
        string? FailureReason,
        string Method,
        string? DeviceName,
        string? IpAddress,
        string? Country,
        string? City
    );
}
