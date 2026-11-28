using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Ledger.Contracts;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CoinBucket.IntegrationTests.Trading;

/// <summary>
/// Portfolio tracker (GRW-003): live valuation of exchange balances via Market prices, snapshot capture
/// by the leader-gated worker (interval hot-adjusted in the running host — no restart needed), daily
/// downsampled history, and authorization. Snapshots target users with order activity in the last 30 days;
/// the test user becomes eligible by placing one order.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PortfolioTests(ApiFactory api)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientAsync()
    {
        var client = api.CreateHttpsClient();
        var email = $"portfolio-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Investor",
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

    private async Task<decimal> ReferencePriceAsync()
    {
        var client = api.CreateClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        while (!cts.IsCancellationRequested)
        {
            using var json = JsonDocument.Parse(
                await (await client.GetAsync("/api/trading/pairs/BTCUSDT/ticker", cts.Token)).Content.ReadAsStringAsync(
                    cts.Token
                )
            );
            if (
                json.RootElement.TryGetProperty("lastPrice", out var last)
                && last.GetString() is { Length: > 0 } text
                && decimal.Parse(text) > 0m
            )
            {
                return decimal.Parse(text);
            }

            await Task.Delay(250, cts.Token);
        }

        throw new TimeoutException("No BTCUSDT reference price in time.");
    }

    [Fact]
    public async Task Portfolio_endpoint_requires_authentication()
    {
        var client = api.CreateHttpsClient();
        (await client.GetAsync("/api/trading/portfolio", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync("/api/trading/portfolio/history", Ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Portfolio_values_balances_and_workers_capture_snapshots_after_trading()
    {
        // Hot-adjust the snapshot cadence on the running host (2s passes for the test).
        var options = api.Services.GetRequiredService<IOptions<TradingEngineOptions>>();
        options.Value.Portfolio.SnapshotIntervalSeconds = 2;

        var (client, userId) = await AuthenticatedClientAsync();

        // No balances yet: zero value, no snapshots, no 24h change.
        var fresh = await client.GetFromJsonAsync<JsonElement>("/api/trading/portfolio", Ct);
        decimal.Parse(fresh.GetProperty("currentValueUsd").GetString()!).ShouldBe(0m);
        fresh.GetProperty("snapshotsAvailable").GetBoolean().ShouldBeFalse();
        (await client.GetFromJsonAsync<JsonElement>("/api/trading/portfolio/history", Ct)).GetArrayLength().ShouldBe(0);

        // Credit BTC and become a trading user by placing one resting order inside the band.
        using (var scope = api.Services.CreateScope())
        {
            var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
            var credit = await ledger.PostAsync(
                new JournalEntryRequest(
                    "Deposit",
                    Guid.NewGuid(),
                    [
                        new LedgerPostingRequest(userId, LedgerAccountPurpose.Available, "BTC", 0.5m),
                        new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, "BTC", -0.5m),
                    ],
                    LedgerActorType.System,
                    Memo: "portfolio test credit",
                    IdempotencyKey: $"portfolio-it:{userId}"
                ),
                Ct
            );
            credit.IsSuccess.ShouldBeTrue();
        }

        var reference = await ReferencePriceAsync();
        var restingPrice = Math.Floor(reference * 0.95m / 0.01m) * 0.01m;
        var placed = await client.PostAsJsonAsync(
            "/api/trading/orders",
            new
            {
                pair = "BTCUSDT",
                side = "sell",
                type = "limit",
                quantity = "0.01",
                price = restingPrice.ToString("0.##"),
            },
            Ct
        );
        placed.StatusCode.ShouldBe(HttpStatusCode.Accepted, await placed.Content.ReadAsStringAsync(Ct));

        // Live valuation follows the credit (BTC priced by the Market module; locked amount included).
        var valued = await client.GetFromJsonAsync<JsonElement>("/api/trading/portfolio", Ct);
        decimal.Parse(valued.GetProperty("currentValueUsd").GetString()!).ShouldBeGreaterThan(0m);
        valued.GetProperty("change24hPct").ValueKind.ShouldBe(JsonValueKind.Null); // no snapshot is 24h old yet

        // The worker snapshots users with order activity: history appears within a few passes.
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        JsonElement history = default;
        while (!cts.IsCancellationRequested)
        {
            history = await client.GetFromJsonAsync<JsonElement>("/api/trading/portfolio/history?days=1", Ct);
            if (history.GetArrayLength() > 0)
            {
                break;
            }

            await Task.Delay(500, cts.Token);
        }

        history.GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);
        decimal.Parse(history[0].GetProperty("totalUsd").GetString()!).ShouldBeGreaterThan(0m);
        history[0].GetProperty("takenAt").ValueKind.ShouldBe(JsonValueKind.String);

        var after = await client.GetFromJsonAsync<JsonElement>("/api/trading/portfolio", Ct);
        after.GetProperty("snapshotsAvailable").GetBoolean().ShouldBeTrue();
    }
}
