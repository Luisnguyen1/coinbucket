using System.Net;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.PublicApi.Infrastructure.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CoinBucket.IntegrationTests.PublicApi;

/// <summary>
/// Signed-request behavior of /api/v1 (API-001/002/003): happy-path account read and order placement
/// through the full HMAC pipeline, plus bad signature 401, stale timestamp 401, scope violation 403,
/// listen-key lifecycle and the weighted rate limiter (429 + headers) against real Redis.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PublicApiSignedTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Signed_account_read_returns_ledger_balances()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read");
        await user.CreditAsync("USDT", 500m);

        var response = await user.GetAsync("/api/v1/account");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.Contains("X-MBX-USED-WEIGHT-1M").ShouldBeTrue();

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        var balances = json.RootElement.GetProperty("balances").EnumerateArray().ToList();
        var usdt = balances.Single(b => b.GetProperty("asset").GetString() == "USDT");
        usdt.GetProperty("free").GetString().ShouldBe("500");
        usdt.GetProperty("locked").GetString().ShouldBe("0");
    }

    [Fact]
    public async Task Bad_signature_and_stale_timestamp_are_unauthorized()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read");

        var tampered = await SignedRequest.SendAsync(
            api.CreateHttpsClient(),
            HttpMethod.Get,
            "/api/v1/account",
            user.KeyId,
            user.Secret,
            signatureOverride: new string('f', 64)
        );
        tampered.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var stale = await SignedRequest.SendAsync(
            api.CreateHttpsClient(),
            HttpMethod.Get,
            "/api/v1/account",
            user.KeyId,
            user.Secret,
            timestampOverride: DateTimeOffset.UtcNow.AddMinutes(-10).ToUnixTimeMilliseconds()
        );
        stale.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        var anonymous = await api.CreateHttpsClient().GetAsync("/api/v1/account", Ct);
        anonymous.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Key_without_the_read_scope_is_forbidden_on_reads()
    {
        var traderOnly = await ApiKeyUser.CreateAsync(api, "trade");

        var read = await traderOnly.GetAsync("/api/v1/account");
        read.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Key_without_the_trade_scope_is_forbidden_on_placement()
    {
        var reader = await ApiKeyUser.CreateAsync(api, "read");

        var place = await reader.SendAsync(
            HttpMethod.Post,
            "/api/v1/order",
            """{"symbol":"BTCUSDT","side":"BUY","type":"LIMIT","quantity":"0.001","price":"100"}"""
        );
        place.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Signed_order_placement_locks_funds_and_cancel_releases_them()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read", "trade");
        await user.CreditAsync("USDT", 10_000m);

        // Place a resting limit buy 5% below the last trade (inside the price band, below the book).
        var reference = await ReferencePriceAsync(user);
        var restingPrice = Math.Floor(reference * 0.95m / 0.01m) * 0.01m;
        var place = await user.SendAsync(
            HttpMethod.Post,
            "/api/v1/order",
            $$"""{"symbol":"BTCUSDT","side":"BUY","type":"LIMIT","quantity":"0.002","price":"{{restingPrice.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture)}}","timeInForce":"GTC","newClientOrderId":"v1-rest-1"}"""
        );
        place.StatusCode.ShouldBe(HttpStatusCode.Accepted, await place.Content.ReadAsStringAsync(Ct));
        using var placed = JsonDocument.Parse(await place.Content.ReadAsStringAsync(Ct));
        placed.RootElement.GetProperty("status").GetString().ShouldBe("NEW");
        placed.RootElement.GetProperty("clientOrderId").GetString().ShouldBe("v1-rest-1");
        var orderId = placed.RootElement.GetProperty("orderId").GetString()!;

        // The ledger lock is visible through the signed account endpoint.
        await EventuallyAsync(
            async () =>
            {
                using var account = JsonDocument.Parse(
                    await (await user.GetAsync("/api/v1/account")).Content.ReadAsStringAsync(Ct)
                );
                return account
                    .RootElement.GetProperty("balances")
                    .EnumerateArray()
                    .Any(b =>
                        b.GetProperty("asset").GetString() == "USDT"
                        && decimal.Parse(b.GetProperty("locked").GetString()!) > 0
                    );
            },
            "the placement lock appearing in balances"
        );

        // openOrders (weight 3) shows the order with Binance names.
        var open = await user.GetAsync("/api/v1/openOrders?symbol=BTCUSDT");
        open.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var openJson = JsonDocument.Parse(await open.Content.ReadAsStringAsync(Ct));
        var row = openJson.RootElement.EnumerateArray().Single(o => o.GetProperty("orderId").GetString() == orderId);
        row.GetProperty("status").GetString().ShouldBe("NEW");
        row.GetProperty("side").GetString().ShouldBe("BUY");
        row.GetProperty("type").GetString().ShouldBe("LIMIT");

        var cancel = await user.SendAsync(HttpMethod.Delete, $"/api/v1/order?symbol=BTCUSDT&orderId={orderId}");
        cancel.StatusCode.ShouldBe(HttpStatusCode.Accepted, await cancel.Content.ReadAsStringAsync(Ct));

        await EventuallyAsync(
            async () =>
            {
                using var account = JsonDocument.Parse(
                    await (await user.GetAsync("/api/v1/account")).Content.ReadAsStringAsync(Ct)
                );
                return account
                    .RootElement.GetProperty("balances")
                    .EnumerateArray()
                    .Any(b =>
                        b.GetProperty("asset").GetString() == "USDT"
                        && decimal.Parse(b.GetProperty("locked").GetString()!) == 0
                    );
            },
            "the cancel releasing the lock"
        );
    }

    [Fact]
    public async Task Invalid_placement_maps_to_trading_error_codes()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read", "trade");
        await user.CreditAsync("USDT", 10_000m);

        // Tick size violation → Trading.InvalidPriceTick (Binance −4014 family).
        var badTick = await user.SendAsync(
            HttpMethod.Post,
            "/api/v1/order",
            """{"symbol":"BTCUSDT","side":"BUY","type":"LIMIT","quantity":"0.001","price":"100.005"}"""
        );
        badTick.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badTick.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.InvalidPriceTick");

        // Missing side → PublicApi 400.
        var badBody = await user.SendAsync(
            HttpMethod.Post,
            "/api/v1/order",
            """{"symbol":"BTCUSDT","type":"LIMIT","quantity":"0.001","price":"100"}"""
        );
        badBody.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badBody.Content.ReadAsStringAsync(Ct)).ShouldContain("PublicApi.InvalidOrderRequest");
    }

    [Fact]
    public async Task Ticker_price_serves_selected_symbols()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read");

        var selected = await user.GetAsync("/api/v1/ticker/price?symbols=BTCUSDT");
        selected.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await selected.Content.ReadAsStringAsync(Ct));
        json.RootElement.GetArrayLength().ShouldBe(1);
        json.RootElement[0].GetProperty("symbol").GetString().ShouldBe("BTCUSDT");
        json.RootElement[0].GetProperty("price").GetString().ShouldNotBeNullOrWhiteSpace();

        var unknown = await user.GetAsync("/api/v1/ticker/price?symbols=NOPEUSDT");
        unknown.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await unknown.Content.ReadAsStringAsync(Ct)).ShouldContain("PublicApi.UnknownSymbol");
    }

    [Fact]
    public async Task Listen_key_lifecycle_issue_keepalive_revoke()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read");

        var create = await user.SendAsync(HttpMethod.Post, "/api/v1/userDataStream");
        create.StatusCode.ShouldBe(HttpStatusCode.OK);
        using var created = JsonDocument.Parse(await create.Content.ReadAsStringAsync(Ct));
        var listenKey = created.RootElement.GetProperty("listenKey").GetString()!;
        listenKey.ShouldStartWith("cbk_listen_");

        var keepalive = await user.SendAsync(HttpMethod.Put, $"/api/v1/userDataStream?listenKey={listenKey}");
        keepalive.StatusCode.ShouldBe(HttpStatusCode.OK);

        var close = await user.SendAsync(HttpMethod.Delete, $"/api/v1/userDataStream?listenKey={listenKey}");
        close.StatusCode.ShouldBe(HttpStatusCode.OK);

        var afterClose = await user.SendAsync(HttpMethod.Put, $"/api/v1/userDataStream?listenKey={listenKey}");
        afterClose.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await afterClose.Content.ReadAsStringAsync(Ct)).ShouldContain("PublicApi.ListenKeyNotFound");
    }

    [Fact]
    public async Task Exceeding_the_weight_budget_returns_429_with_headers()
    {
        var user = await ApiKeyUser.CreateAsync(api, "read");

        // Hot-adjust the budgets so the shared host's OTHER tests (which also burn the per-IP window)
        // cannot influence this assertion: tiny key budget to cross in a few calls, huge IP budget so
        // only the key path can produce the 429.
        var rateLimits = api.Services.GetRequiredService<IOptions<PublicApiRateLimitOptions>>().Value;
        var (oldKey, oldIp) = (rateLimits.KeyWeightPerMinute, rateLimits.IpWeightPerMinute);
        rateLimits.KeyWeightPerMinute = 25;
        rateLimits.IpWeightPerMinute = 100_000_000;
        try
        {
            // exchangeInfo costs weight 10 per call; the 25/min key budget crosses on the third call.
            HttpResponseMessage? limited = null;
            for (var i = 0; i < 10 && limited is null; i++)
            {
                var response = await user.GetAsync("/api/v1/exchangeInfo");
                if (response.StatusCode == HttpStatusCode.TooManyRequests)
                {
                    limited = response;
                }
            }

            limited.ShouldNotBeNull("weight-10 exchangeInfo calls must exceed the 25/min key budget");
            limited.Headers.Contains("X-MBX-USED-WEIGHT-1M").ShouldBeTrue();
            limited.Headers.Contains("Retry-After").ShouldBeTrue();
            long.Parse(
                    limited.Headers.GetValues("X-MBX-USED-WEIGHT-1M").Single(),
                    System.Globalization.CultureInfo.InvariantCulture
                )
                .ShouldBeGreaterThanOrEqualTo(25);
        }
        finally
        {
            rateLimits.KeyWeightPerMinute = oldKey;
            rateLimits.IpWeightPerMinute = oldIp;
        }
    }

    private async Task<decimal> ReferencePriceAsync(ApiKeyUser user)
    {
        using var ticker = JsonDocument.Parse(
            await (await user.GetAsync("/api/v1/ticker/24hr?symbol=BTCUSDT")).Content.ReadAsStringAsync(Ct)
        );
        return decimal.Parse(ticker.RootElement.GetProperty("lastPrice").GetString()!);
    }

    private static async Task EventuallyAsync(Func<Task<bool>> predicate, string what, TimeSpan? timeout = null)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(Ct);
        cts.CancelAfter(timeout ?? TimeSpan.FromSeconds(30));
        while (!await predicate())
        {
            cts.Token.ThrowIfCancellationRequested();
            await Task.Delay(250, cts.Token);
        }
    }
}
