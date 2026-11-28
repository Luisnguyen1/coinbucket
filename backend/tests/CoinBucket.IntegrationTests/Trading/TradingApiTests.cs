using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Ledger.Contracts;
using Microsoft.Extensions.DependencyInjection;

namespace CoinBucket.IntegrationTests.Trading;

/// <summary>
/// Trading API happy paths and failures (TRD-001/002/005/006/008/009, MDX, TUI-004-BE) against the real
/// API (Docker): public pairs/depth/ticker/trades, authenticated placement with filters/locks/idempotency,
/// cancel, settlement into balances, fee tier, assets valuation and admin authorization. The demo market
/// maker (enabled in Development) seeds live quotes, so tests poll for depth/trades with timeouts.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class TradingApiTests(ApiFactory api)
{
    private const string Password = "Sup3rSecret!";
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(
            HttpStatusCode.OK,
            $"GET {url} failed: {await response.Content.ReadAsStringAsync(Ct)}"
        );
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
    }

    private static async Task PollAsync(Func<Task<bool>> predicate, string what, TimeSpan? timeout = null)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(30));
        while (!await predicate())
        {
            await Task.Delay(250, cts.Token);
        }
    }

    private async Task<(HttpClient Client, Guid UserId)> AuthenticatedClientWithUserAsync()
    {
        var client = api.CreateHttpsClient();
        var email = $"trader-{Guid.NewGuid():N}@example.com";
        var register = await client.PostAsJsonAsync(
            "/api/auth/register",
            new
            {
                email,
                password = Password,
                displayName = "Trader",
            },
            Ct
        );
        register.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        var login = await client.PostAsJsonAsync("/api/auth/login", new { email, password = Password }, Ct);
        login.StatusCode.ShouldBe(HttpStatusCode.OK);
        var auth = await login.Content.ReadFromJsonAsync<JsonElement>(Ct);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            auth.GetProperty("accessToken").GetString()
        );
        // Register no longer returns the user id (anti-enumeration); read it from the authenticated profile.
        var me = await client.GetFromJsonAsync<JsonElement>("/api/auth/me", Ct);
        return (client, me.GetProperty("id").GetGuid());
    }

    /// <summary>Credits the user via the ledger Adjustment account — the same surface the admin flow uses.</summary>
    private async Task CreditAsync(Guid userId, string asset, decimal amount)
    {
        using var scope = api.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        var credit = await ledger.PostAsync(
            new JournalEntryRequest(
                "Deposit",
                Guid.NewGuid(),
                [
                    new LedgerPostingRequest(userId, LedgerAccountPurpose.Available, asset, amount),
                    new LedgerPostingRequest(null, LedgerAccountPurpose.Adjustment, asset, -amount),
                ],
                LedgerActorType.System,
                Memo: "test credit",
                IdempotencyKey: $"trading-it:{userId}:{asset}"
            ),
            Ct
        );
        credit.IsSuccess.ShouldBeTrue();
    }

    private async Task<Dictionary<string, decimal>> BalancesAsync(Guid userId)
    {
        using var scope = api.Services.CreateScope();
        var ledger = scope.ServiceProvider.GetRequiredService<ILedgerApi>();
        return (await ledger.GetBalancesAsync(userId, Ct)).ToDictionary(b => b.AssetCode, b => b.Available);
    }

    private async Task<decimal> ReferencePriceAsync(string symbol)
    {
        // The demo bot anchors to market prices; read the seeded pair's eventual ticker/depth.
        var client = api.CreateClient();
        decimal price = 0m;
        await PollAsync(
            async () =>
            {
                using var json = await GetJsonAsync(client, $"/api/trading/pairs/{symbol}/ticker");
                var last =
                    json.RootElement.TryGetProperty("lastPrice", out var lp) && lp.GetString() is { Length: > 0 } s
                        ? decimal.Parse(s, System.Globalization.CultureInfo.InvariantCulture)
                        : 0m;
                if (last > 0m)
                {
                    price = last;
                    return true;
                }

                return false;
            },
            $"{symbol} ticker"
        );
        return price;
    }

    private sealed record PlaceResponse(
        Guid OrderId,
        string? ClientOrderId,
        string Pair,
        string Status,
        string? Reason
    );

    private static async Task<HttpResponseMessage> PlaceAsync(
        HttpClient client,
        string pair,
        string side,
        string type,
        string quantity,
        string? price = null,
        string? timeInForce = null,
        string? clientOrderId = null,
        string? idempotencyKey = null
    )
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/trading/orders")
        {
            Content = JsonContent.Create(
                new
                {
                    pair,
                    side,
                    type,
                    timeInForce,
                    quantity,
                    price,
                    stopPrice = (string?)null,
                    stp = (string?)null,
                    clientOrderId,
                }
            ),
        };
        if (idempotencyKey is not null)
        {
            request.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return await client.SendAsync(request, Ct);
    }

    [Fact]
    public async Task Public_pairs_endpoint_lists_seeded_pairs_with_string_filters()
    {
        using var json = await GetJsonAsync(api.CreateClient(), "/api/trading/pairs");
        var pairs = json.RootElement.EnumerateArray().ToList();
        pairs.Count.ShouldBeGreaterThanOrEqualTo(3);
        var symbols = pairs.Select(p => p.GetProperty("symbol").GetString()).ToList();
        symbols.ShouldContain("BTCUSDT");
        symbols.ShouldContain("ETHUSDT");
        symbols.ShouldContain("BNBUSDT");

        var btc = pairs.Single(p => p.GetProperty("symbol").GetString() == "BTCUSDT");
        btc.GetProperty("baseAsset").GetString().ShouldBe("BTC");
        btc.GetProperty("quoteAsset").GetString().ShouldBe("USDT");
        btc.GetProperty("status").GetString().ShouldBe("trading");
        btc.GetProperty("tickSize").GetString().ShouldBe("0.01");
        btc.GetProperty("stepSize").GetString().ShouldBe("0.000001");
        btc.GetProperty("minNotional").GetString().ShouldBe("10");
    }

    [Fact]
    public async Task Demo_market_maker_produces_depth_trades_and_ticker()
    {
        var client = api.CreateClient();

        await PollAsync(
            async () =>
            {
                using var json = await GetJsonAsync(client, "/api/trading/pairs/BTCUSDT/depth?level=20");
                return json.RootElement.GetProperty("bids").GetArrayLength() >= 3
                    && json.RootElement.GetProperty("asks").GetArrayLength() >= 3;
            },
            "demo bot depth"
        );

        await PollAsync(
            async () =>
            {
                using var json = await GetJsonAsync(client, "/api/trading/pairs/BTCUSDT/trades?limit=10");
                return json.RootElement.GetArrayLength() > 0;
            },
            "demo bot trades"
        );

        using var ticker = await GetJsonAsync(client, "/api/trading/pairs/BTCUSDT/ticker");
        ticker.RootElement.GetProperty("volumeBase").GetString().ShouldNotBeNullOrEmpty();
        ticker.RootElement.GetProperty("bestBid").GetString().ShouldNotBeNullOrEmpty();
        ticker.RootElement.GetProperty("bestAsk").GetString().ShouldNotBeNullOrEmpty();

        using var candles = await GetJsonAsync(client, "/api/trading/pairs/BTCUSDT/candles?interval=1m&limit=10");
        candles.RootElement.GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);
        var candle = candles.RootElement[0];
        candle.GetProperty("open").GetString().ShouldNotBeNullOrEmpty();
        candle.GetProperty("volumeBase").GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task Place_order_requires_authentication()
    {
        var client = api.CreateHttpsClient();
        var response = await PlaceAsync(client, "BTCUSDT", "buy", "limit", "0.001", price: "100");
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Place_order_rejects_invalid_tick_step_and_missing_funds_with_detail()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();

        // Tick violation: 100.005 is not a multiple of 0.01.
        var badTick = await PlaceAsync(client, "BTCUSDT", "buy", "limit", "0.001", price: "100.005");
        badTick.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var tickBody = await badTick.Content.ReadAsStringAsync(Ct);
        tickBody.ShouldContain("Trading.InvalidPriceTick");

        // Step violation.
        var badStep = await PlaceAsync(client, "BTCUSDT", "buy", "limit", "0.0000005", price: "100");
        badStep.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badStep.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.InvalidQuantityStep");

        // Unknown pair.
        var unknown = await PlaceAsync(client, "NOPEUSDT", "buy", "limit", "0.001", price: "100");
        unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.PairNotFound");

        // Insufficient funds carries asset/required/available detail.
        await CreditAsync(userId, "USDT", 100m);
        // Price at the live last price so the risk-band check passes and funds are the only failure.
        var reference = await ReferencePriceAsync("BTCUSDT");
        var poor = await PlaceAsync(
            client,
            "BTCUSDT",
            "buy",
            "limit",
            "1",
            price: reference.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)
        );
        poor.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var poorBody = JsonNode.Parse(await poor.Content.ReadAsStringAsync(Ct))!;
        poorBody["code"]!.GetValue<string>().ShouldBe("Trading.InsufficientFunds");
        poorBody["asset"]!.GetValue<string>().ShouldBe("USDT");
        decimal.Parse(poorBody["required"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBe(
                decimal.Parse(
                    reference.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                    System.Globalization.CultureInfo.InvariantCulture
                )
            );
        poorBody["available"]!.GetValue<string>().ShouldBe("100");
    }

    [Fact]
    public async Task Limit_order_places_locks_funds_and_cancels_releasing_them()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await CreditAsync(userId, "USDT", 10_000m);

        var reference = await ReferencePriceAsync("BTCUSDT");
        var restingPrice = Math.Floor(reference * 0.95m / 0.01m) * 0.01m; // inside the 10% band, below the book

        var placed = await PlaceAsync(
            client,
            "BTCUSDT",
            "buy",
            "limit",
            "0.002",
            price: restingPrice.ToString("0.##"),
            clientOrderId: "it-rest-1"
        );
        placed.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var order = (await placed.Content.ReadFromJsonAsync<PlaceResponse>(Ct))!;
        order.Status.ShouldBe("new");
        order.ClientOrderId.ShouldBe("it-rest-1");

        // Locked: quote balance dropped by qty*price.
        (await BalancesAsync(userId))["USDT"]
            .ShouldBe(10_000m - 0.002m * restingPrice);

        // Visible in open orders and by client id.
        using var open = await GetJsonAsync(client, "/api/trading/orders/open?pair=BTCUSDT");
        open.RootElement.EnumerateArray()
            .Any(o => o.GetProperty("orderId").GetString() == order.OrderId.ToString())
            .ShouldBeTrue();
        using var byClient = await GetJsonAsync(client, "/api/trading/orders/by-client-id/it-rest-1");
        byClient.RootElement.GetProperty("orderId").GetString().ShouldBe(order.OrderId.ToString());

        // Duplicate client order id is rejected.
        var duplicate = await PlaceAsync(
            client,
            "BTCUSDT",
            "buy",
            "limit",
            "0.002",
            price: restingPrice.ToString("0.##"),
            clientOrderId: "it-rest-1"
        );
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        // Cancel releases the lock.
        var cancel = await client.DeleteAsync($"/api/trading/orders/{order.OrderId}", Ct);
        cancel.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await PollAsync(
            async () => (await BalancesAsync(userId)).GetValueOrDefault("USDT") == 10_000m,
            "lock released"
        );
    }

    [Fact]
    public async Task Idempotency_key_replays_the_same_order()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await CreditAsync(userId, "USDT", 10_000m);
        var reference = await ReferencePriceAsync("BTCUSDT");
        var price = Math.Floor(reference * 0.95m / 0.01m) * 0.01m;
        var key = $"it-idem-{Guid.NewGuid():N}";

        var first = await PlaceAsync(
            client,
            "BTCUSDT",
            "buy",
            "limit",
            "0.001",
            price: price.ToString("0.##"),
            idempotencyKey: key
        );
        first.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var firstOrder = (await first.Content.ReadFromJsonAsync<PlaceResponse>(Ct))!;

        var second = await PlaceAsync(
            client,
            "BTCUSDT",
            "buy",
            "limit",
            "0.001",
            price: price.ToString("0.##"),
            idempotencyKey: key
        );
        second.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var secondOrder = (await second.Content.ReadFromJsonAsync<PlaceResponse>(Ct))!;
        secondOrder.OrderId.ShouldBe(firstOrder.OrderId);
    }

    [Fact]
    public async Task Market_buy_executes_settles_and_shows_in_trade_history_and_assets()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await CreditAsync(userId, "USDT", 100_000m);
        _ = await ReferencePriceAsync("BTCUSDT"); // wait until the demo bot has quoted/traded

        var placed = await PlaceAsync(client, "BTCUSDT", "buy", "market", "0.001");
        placed.StatusCode.ShouldBe(HttpStatusCode.Accepted, await placed.Content.ReadAsStringAsync(Ct));
        var order = (await placed.Content.ReadFromJsonAsync<PlaceResponse>(Ct))!;
        order.Status.ShouldBe("new");

        // The fill settles into the ledger: BTC available arrives, USDT locked remainder returns.
        await PollAsync(
            async () => (await BalancesAsync(userId)).GetValueOrDefault("BTC") >= 0.00099m,
            "settlement credits base",
            timeout: TimeSpan.FromSeconds(45)
        );

        using var trades = await GetJsonAsync(client, "/api/trading/trades/history?pair=BTCUSDT");
        trades.RootElement.GetProperty("items").GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);
        var trade = trades.RootElement.GetProperty("items")[0];
        trade.GetProperty("role").GetString().ShouldBe("taker");
        trade.GetProperty("fee").GetString().ShouldNotBeNullOrEmpty();
        trade.GetProperty("feeAsset").GetString().ShouldBe("BTC");

        using var history = await GetJsonAsync(client, "/api/trading/orders/history?pair=BTCUSDT");
        history.RootElement.GetProperty("items").GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);

        using var assets = await GetJsonAsync(client, "/api/trading/my/assets");
        var balances = assets.RootElement.GetProperty("balances");
        balances.EnumerateArray().Any(b => b.GetProperty("assetCode").GetString() == "BTC").ShouldBeTrue();
        assets.RootElement.GetProperty("estimatedUsdTotal").GetString().ShouldNotBe("0");

        using var fees = await GetJsonAsync(client, "/api/trading/fees");
        fees.RootElement.GetProperty("tier").GetInt32().ShouldBe(0);
        fees.RootElement.GetProperty("makerBps").GetInt32().ShouldBe(10);
    }

    [Fact]
    public async Task Price_band_rejects_far_limit_prices()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await CreditAsync(userId, "USDT", 10_000_000m);
        var reference = await ReferencePriceAsync("BTCUSDT");
        var far = Math.Floor(reference * 0.5m / 0.01m) * 0.01m; // 50% below: far outside the 10% band

        var rejected = await PlaceAsync(client, "BTCUSDT", "buy", "limit", "0.001", price: far.ToString("0.##"));
        rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await rejected.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.PriceBandExceeded");
    }

    [Fact]
    public async Task Admin_pair_and_fee_endpoints_require_trading_admin_role()
    {
        var (client, _) = await AuthenticatedClientWithUserAsync();
        (await client.GetAsync("/api/trading/admin/pairs", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await client.GetAsync("/api/trading/admin/fees", Ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Amend_down_reduces_quantity_and_releases_part_of_the_lock()
    {
        var (client, userId) = await AuthenticatedClientWithUserAsync();
        await CreditAsync(userId, "USDT", 100_000m);
        var reference = await ReferencePriceAsync("BTCUSDT");
        var price = Math.Floor(reference * 0.95m / 0.01m) * 0.01m;

        var placed = await PlaceAsync(client, "BTCUSDT", "buy", "limit", "0.01", price: price.ToString("0.##"));
        placed.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var order = (await placed.Content.ReadFromJsonAsync<PlaceResponse>(Ct))!;

        var afterPlace = (await BalancesAsync(userId))["USDT"];
        afterPlace.ShouldBe(100_000m - 0.01m * price);

        var amend = await client.PatchAsJsonAsync(
            $"/api/trading/orders/{order.OrderId}",
            new { quantity = "0.004" },
            Ct
        );
        amend.StatusCode.ShouldBe(HttpStatusCode.Accepted, await amend.Content.ReadAsStringAsync(Ct));

        await PollAsync(
            async () => (await BalancesAsync(userId))["USDT"] == 100_000m - 0.004m * price,
            "amend releases the freed lock"
        );

        _ = await client.DeleteAsync($"/api/trading/orders/{order.OrderId}", Ct);
    }
}
