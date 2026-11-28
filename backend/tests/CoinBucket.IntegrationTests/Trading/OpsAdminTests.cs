using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Identity.Domain.Users;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Trading;

/// <summary>
/// ADX-002: admin vận hành sàn. Bao phủ auth (401/403), overview engine/quyết toán,
/// danh sách job quyết toán và validate lý do khi thử lại.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class OpsAdminTests(ApiFactory factory)
{
    private const string TradingAdminRole = "trading-admin";
    private const string Password = "OpsAdmin-Passw0rd!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Ops_endpoints_require_authentication()
    {
        var client = factory.CreateHttpsClient();

        (await client.GetAsync("/api/admin/trading/ops/overview", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/admin/trading/settlements", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (
            await client.PostAsJsonAsync(
                $"/api/admin/trading/settlements/{Guid.NewGuid()}/retry",
                new { reason = "A valid operational reason" },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Ops_endpoints_forbid_users_without_the_trading_admin_role()
    {
        var client = await CreateUserAsync($"plain-{Guid.NewGuid():N}@example.com", withAdminRole: false);

        (await client.GetAsync("/api/admin/trading/ops/overview", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/admin/trading/settlements", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (
            await client.PostAsJsonAsync(
                $"/api/admin/trading/settlements/{Guid.NewGuid()}/retry",
                new { reason = "A valid operational reason" },
                Ct
            )
        ).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Overview_returns_engine_health_and_settlement_counters()
    {
        var admin = await CreateUserAsync($"ops-{Guid.NewGuid():N}@example.com", withAdminRole: true);

        using var json = await GetJsonAsync(admin, "/api/admin/trading/ops/overview");
        var root = json.RootElement;

        root.GetProperty("engineEnabled").GetBoolean().ShouldBeTrue();
        root.GetProperty("generatedAt").GetDateTimeOffset().ShouldNotBe(default);

        var pairs = root.GetProperty("pairs");
        pairs.ValueKind.ShouldBe(JsonValueKind.Array);
        pairs.GetArrayLength().ShouldBeGreaterThan(0);

        var first = pairs[0];
        first.GetProperty("symbol").GetString().ShouldNotBeNullOrWhiteSpace();
        first.GetProperty("projectionLag").GetInt64().ShouldBeGreaterThanOrEqualTo(0);
        first.GetProperty("engine").GetProperty("queueDepth").GetInt32().ShouldBeGreaterThanOrEqualTo(0);

        var settlement = root.GetProperty("settlement");
        settlement.GetProperty("pending").GetInt32().ShouldBeGreaterThanOrEqualTo(0);
        settlement.GetProperty("failed").GetInt32().ShouldBeGreaterThanOrEqualTo(0);
        settlement.GetProperty("oldestPendingAgeSeconds").GetInt64().ShouldBeGreaterThanOrEqualTo(0);

        root.GetProperty("alerts").ValueKind.ShouldBe(JsonValueKind.Array);
    }

    [Fact]
    public async Task Settlement_jobs_echo_the_requested_page_and_status()
    {
        var admin = await CreateUserAsync($"ops-{Guid.NewGuid():N}@example.com", withAdminRole: true);

        using var json = await GetJsonAsync(admin, "/api/admin/trading/settlements?status=all&page=1&pageSize=5");
        var root = json.RootElement;

        root.GetProperty("page").GetInt32().ShouldBe(1);
        root.GetProperty("pageSize").GetInt32().ShouldBe(5);
        root.GetProperty("totalCount").GetInt32().ShouldBeGreaterThanOrEqualTo(0);
        root.GetProperty("items").ValueKind.ShouldBe(JsonValueKind.Array);
    }

    [Fact]
    public async Task Retry_settlement_rejects_a_short_reason_and_reports_unknown_trades()
    {
        var admin = await CreateUserAsync($"ops-{Guid.NewGuid():N}@example.com", withAdminRole: true);

        var shortReason = await admin.PostAsJsonAsync(
            $"/api/admin/trading/settlements/{Guid.NewGuid()}/retry",
            new { reason = "short" },
            Ct
        );
        shortReason.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var longReason = await admin.PostAsJsonAsync(
            $"/api/admin/trading/settlements/{Guid.NewGuid()}/retry",
            new { reason = new string('x', 1025) },
            Ct
        );
        longReason.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var unknownTrade = await admin.PostAsJsonAsync(
            $"/api/admin/trading/settlements/{Guid.NewGuid()}/retry",
            new { reason = "A valid operational reason" },
            Ct
        );
        unknownTrade.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<HttpClient> CreateUserAsync(string email, bool withAdminRole)
    {
        var client = factory.CreateHttpsClient();
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Ops Admin",
            },
            Ct
        );
        register.IsSuccessStatusCode.ShouldBeTrue(await register.Content.ReadAsStringAsync(Ct));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<User>>();
            var user = await users.FindByEmailAsync(email);
            user.ShouldNotBeNull();

            if (withAdminRole)
            {
                var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<Guid>>>();
                if (!await roles.RoleExistsAsync(TradingAdminRole))
                {
                    (await roles.CreateAsync(new IdentityRole<Guid>(TradingAdminRole))).Succeeded.ShouldBeTrue();
                }

                (await users.AddToRoleAsync(user, TradingAdminRole)).Succeeded.ShouldBeTrue();
            }
        }

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.GetProperty("accessToken").GetString()
        );
        return client;
    }

    private static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(
            HttpStatusCode.OK,
            $"GET {url} failed: {await response.Content.ReadAsStringAsync(Ct)}"
        );
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
    }
}
