using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Market.Application.Sync;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Market;

/// <summary>
/// Price alerts (GRW-001): create/list/delete over the auth contract, limits, and the trigger path —
/// evaluation runs inside MarketDataSyncService after each tick batch, so tests drive a sync explicitly
/// (the background worker is disabled in the test host) and assert the alert flips to Triggered plus the
/// in-app notification ("price.alert") lands in the notification center.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PriceAlertsTests(ApiFactory api)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientAsync()
    {
        var client = api.CreateHttpsClient();
        var email = $"alerts-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Alerts",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.GetProperty("accessToken").GetString()
        );
        // Register no longer returns the user id (anti-enumeration); read it from the authenticated profile.
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me", Ct);
        return (client, me.GetProperty("id").GetGuid());
    }

    private static async Task<JsonElement> PostAlertAsync(
        HttpClient client,
        string slug,
        string kind,
        decimal? value,
        decimal? percent
    )
    {
        var response = await client.PostAsJsonAsync(
            "/api/market/alerts",
            new
            {
                slug,
                kind,
                value,
                percent,
            },
            Ct
        );
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
        return await response.Content.ReadFromJsonAsync<JsonElement>(Ct);
    }

    [Fact]
    public async Task Alerts_require_authentication()
    {
        var client = api.CreateHttpsClient();
        (await client.GetAsync("/api/market/alerts", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (
            await client.PostAsJsonAsync(
                "/api/market/alerts",
                new
                {
                    slug = "bitcoin",
                    kind = "above",
                    value = 1m,
                },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Create_list_and_delete_an_alert()
    {
        var (client, _) = await AuthenticatedClientAsync();

        var alert = await PostAlertAsync(client, "bitcoin", "above", value: 1_000_000m, percent: null);
        alert.GetProperty("slug").GetString().ShouldBe("bitcoin");
        alert.GetProperty("kind").GetString().ShouldBe("above");
        alert.GetProperty("status").GetString().ShouldBe("active");
        alert.GetProperty("value").GetDecimal().ShouldBe(1_000_000m);
        alert.GetProperty("id").GetGuid().ShouldNotBe(Guid.Empty);

        var list = await client.GetFromJsonAsync<JsonElement>("/api/market/alerts", Ct);
        list.GetArrayLength().ShouldBe(1);
        list[0].GetProperty("status").GetString().ShouldBe("active");

        // Status filter narrows the list.
        var empty = await client.GetFromJsonAsync<JsonElement>("/api/market/alerts?status=triggered", Ct);
        empty.GetArrayLength().ShouldBe(0);

        var id = alert.GetProperty("id").GetGuid();
        (await client.DeleteAsync($"/api/market/alerts/{id}", Ct)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var canceled = await client.GetFromJsonAsync<JsonElement>("/api/market/alerts?status=canceled", Ct);
        canceled.GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task Create_rejects_unknown_coin_and_mismatched_kind_fields()
    {
        var (client, _) = await AuthenticatedClientAsync();

        var unknown = await client.PostAsJsonAsync(
            "/api/market/alerts",
            new
            {
                slug = "nope-coin",
                kind = "above",
                value = 10m,
            },
            Ct
        );
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldContain("Market.CoinNotFound");

        var mismatch = await client.PostAsJsonAsync(
            "/api/market/alerts",
            new
            {
                slug = "bitcoin",
                kind = "above",
                value = 10m,
                percent = 5m,
            },
            Ct
        );
        mismatch.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Alert_limit_blocks_the_26th_active_alert()
    {
        var (client, _) = await AuthenticatedClientAsync();

        for (var i = 0; i < 25; i++)
        {
            await PostAlertAsync(client, "bitcoin", "above", value: 1_000_000m + i, percent: null);
        }

        var overflow = await client.PostAsJsonAsync(
            "/api/market/alerts",
            new
            {
                slug = "ethereum",
                kind = "above",
                value = 100m,
            },
            Ct
        );
        overflow.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await overflow.Content.ReadAsStringAsync(Ct)).ShouldContain("Market.AlertLimitReached");

        // Deleting one frees a slot.
        var list = await client.GetFromJsonAsync<JsonElement>("/api/market/alerts?status=active", Ct);
        var oldest = list[0].GetProperty("id").GetGuid();
        await client.DeleteAsync($"/api/market/alerts/{oldest}", Ct);
        var again = await client.PostAsJsonAsync(
            "/api/market/alerts",
            new
            {
                slug = "ethereum",
                kind = "above",
                value = 100m,
            },
            Ct
        );
        again.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Sync_triggers_alert_and_delivers_in_app_notification()
    {
        var (client, userId) = await AuthenticatedClientAsync();

        // "below $1B" is satisfied by every simulated BTC price.
        await PostAlertAsync(client, "bitcoin", "below", value: 1_000_000_000m, percent: null);

        await using var scope = api.Services.CreateAsyncScope();
        var synced = await scope
            .ServiceProvider.GetRequiredService<MarketDataSyncService>()
            .SyncAsync(topCoins: 20, Ct);
        synced.ShouldBeGreaterThanOrEqualTo(1);

        var triggered = await client.GetFromJsonAsync<JsonElement>("/api/market/alerts?status=triggered", Ct);
        triggered.GetArrayLength().ShouldBe(1);
        triggered[0].GetProperty("triggerPrice").GetDecimal().ShouldBeGreaterThan(0m);
        triggered[0].GetProperty("triggeredAt").ValueKind.ShouldBe(JsonValueKind.String);

        // The in-app notification (type "price.alert") reached the notification center.
        var notifications = await client.GetFromJsonAsync<JsonElement>("/api/notifications", Ct);
        var items = notifications.GetProperty("items");
        var alertNotification = items.EnumerateArray().Single(n => n.GetProperty("type").GetString() == "price.alert");
        alertNotification.GetProperty("title").GetString()!.ShouldContain("BTC");
        alertNotification.GetProperty("body").GetString()!.ShouldNotBeNullOrEmpty();

        // A triggered alert never re-fires on the next sync.
        await scope.ServiceProvider.GetRequiredService<MarketDataSyncService>().SyncAsync(topCoins: 20, Ct);
        var stillOne = await client.GetFromJsonAsync<JsonElement>("/api/market/alerts?status=triggered", Ct);
        stillOne.GetArrayLength().ShouldBe(1);

        _ = userId;
    }

    [Fact]
    public async Task Delete_only_touches_own_alerts()
    {
        var (owner, _) = await AuthenticatedClientAsync();
        var (stranger, _) = await AuthenticatedClientAsync();

        var alert = await PostAlertAsync(owner, "bitcoin", "above", value: 1_000_000m, percent: null);
        var id = alert.GetProperty("id").GetGuid();

        var forbidden = await stranger.DeleteAsync($"/api/market/alerts/{id}", Ct);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // The owner still sees it active.
        var list = await owner.GetFromJsonAsync<JsonElement>("/api/market/alerts?status=active", Ct);
        list.GetArrayLength().ShouldBe(1);
    }
}
