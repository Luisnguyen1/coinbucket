using System.Net;
using System.Text.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.PublicApi;

/// <summary>
/// Public /api/v1 market data happy paths (API-001) against the real API: the demo market maker seeds
/// BTCUSDT quotes, so depth/trades/ticker/klines are polled with timeouts like the Trading tests.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class PublicApiEndpointsTests(ApiFactory api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<JsonDocument> GetJsonAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url, Ct);
        response.StatusCode.ShouldBe(
            HttpStatusCode.OK,
            $"GET {url} failed: {await response.Content.ReadAsStringAsync(Ct)}"
        );
        response.Headers.Contains("X-MBX-USED-WEIGHT-1M").ShouldBeTrue("every /api/v1 response is stamped");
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

    [Fact]
    public async Task Ping_returns_empty_object()
    {
        using var json = await GetJsonAsync(api.CreateClient(), "/api/v1/ping");
        json.RootElement.EnumerateObject().ShouldBeEmpty();
    }

    [Fact]
    public async Task Time_returns_server_time_in_milliseconds()
    {
        using var json = await GetJsonAsync(api.CreateClient(), "/api/v1/time");
        var serverTime = json.RootElement.GetProperty("serverTime").GetInt64();
        Math.Abs(serverTime - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()).ShouldBeLessThan(10_000);
    }

    [Fact]
    public async Task ExchangeInfo_lists_symbols_with_filters()
    {
        using var json = await GetJsonAsync(api.CreateClient(), "/api/v1/exchangeInfo");
        var symbols = json.RootElement.GetProperty("symbols").EnumerateArray().ToList();
        symbols.ShouldNotBeEmpty();
        var btc = symbols.Single(s => s.GetProperty("symbol").GetString() == "BTCUSDT");
        btc.GetProperty("status").GetString().ShouldBeOneOf("TRADING", "HALT");
        btc.GetProperty("baseAsset").GetString().ShouldBe("BTC");
        btc.GetProperty("quoteAsset").GetString().ShouldBe("USDT");
        decimal.Parse(btc.GetProperty("tickSize").GetString()!, System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBeGreaterThan(0m);
        btc.GetProperty("permissions").EnumerateArray().Single().GetString().ShouldBe("SPOT");
    }

    [Fact]
    public async Task Depth_returns_ordered_bids_and_asks_for_every_documented_limit()
    {
        var client = api.CreateClient();
        await PollAsync(
            async () =>
            {
                using var json = await GetJsonAsync(client, "/api/v1/depth?symbol=BTCUSDT&limit=20");
                return json.RootElement.GetProperty("bids").GetArrayLength() > 0;
            },
            "the demo bot quoting BTCUSDT"
        );

        foreach (var limit in new[] { 5, 10, 20, 50, 100 })
        {
            using var json = await GetJsonAsync(client, $"/api/v1/depth?symbol=BTCUSDT&limit={limit}");
            var root = json.RootElement;
            root.GetProperty("lastUpdateId").GetInt64().ShouldBeGreaterThanOrEqualTo(0);
            var bids = root.GetProperty("bids").EnumerateArray().ToList();
            var asks = root.GetProperty("asks").EnumerateArray().ToList();
            bids.ShouldNotBeEmpty($"depth at limit {limit} should have bids once the demo bot quotes");
            bids.Count.ShouldBeLessThanOrEqualTo(limit);
            asks.Count.ShouldBeLessThanOrEqualTo(limit);
            Descends(bids).ShouldBeTrue("bids must descend");
            Ascends(asks).ShouldBeTrue("asks must ascend");
        }
    }

    [Fact]
    public async Task Depth_rejects_invalid_limit_and_unknown_symbol()
    {
        var client = api.CreateClient();

        var badLimit = await client.GetAsync("/api/v1/depth?symbol=BTCUSDT&limit=25", Ct);
        badLimit.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badLimit.Content.ReadAsStringAsync(Ct)).ShouldContain("PublicApi.InvalidDepthLimit");

        var badSymbol = await client.GetAsync("/api/v1/depth?symbol=NOPEUSDT&limit=20", Ct);
        badSymbol.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badSymbol.Content.ReadAsStringAsync(Ct)).ShouldContain("Trading.PairNotFound");
    }

    [Fact]
    public async Task Trades_returns_binance_shaped_entries()
    {
        var client = api.CreateClient();
        await PollAsync(
            async () =>
            {
                using var json = await GetJsonAsync(client, "/api/v1/trades?symbol=BTCUSDT&limit=50");
                return json.RootElement.GetArrayLength() > 0;
            },
            "the demo bot printing trades"
        );

        using var trades = await GetJsonAsync(client, "/api/v1/trades?symbol=BTCUSDT&limit=50");
        var first = trades.RootElement.EnumerateArray().First();
        first.GetProperty("id").GetString().ShouldNotBeNullOrWhiteSpace();
        first.GetProperty("price").GetString().ShouldNotBeNullOrWhiteSpace();
        first.GetProperty("qty").GetString().ShouldNotBeNullOrWhiteSpace();
        first.GetProperty("isBuyerMaker").ValueKind.ShouldBeOneOf(JsonValueKind.True, JsonValueKind.False);
        first.GetProperty("time").GetInt64().ShouldBeGreaterThan(0);
    }

    [Fact]
    public async Task Ticker24hr_serves_one_symbol_and_all_symbols()
    {
        var client = api.CreateClient();

        // The demo bot needs a moment to print its first trade; wait for the price instead of racing it.
        await PollAsync(
            async () =>
            {
                using var ticker = await GetJsonAsync(client, "/api/v1/ticker/24hr?symbol=BTCUSDT");
                return ticker.RootElement.GetProperty("lastPrice").ValueKind == JsonValueKind.String;
            },
            "the demo bot trading BTCUSDT"
        );

        using var single = await GetJsonAsync(client, "/api/v1/ticker/24hr?symbol=BTCUSDT");
        single.RootElement.GetProperty("symbol").GetString().ShouldBe("BTCUSDT");
        single
            .RootElement.GetProperty("lastPrice")
            .GetString()
            .ShouldNotBeNull("the demo bot trades BTCUSDT continuously");
        single.RootElement.GetProperty("volume").GetString().ShouldNotBeNullOrWhiteSpace();

        using var all = await GetJsonAsync(client, "/api/v1/ticker/24hr");
        all.RootElement.ValueKind.ShouldBe(JsonValueKind.Array);
        all.RootElement.GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);
        all.RootElement.EnumerateArray().Any(t => t.GetProperty("symbol").GetString() == "BTCUSDT").ShouldBeTrue();
    }

    [Fact]
    public async Task Klines_returns_binance_style_arrays_of_strings()
    {
        var client = api.CreateClient();
        await PollAsync(
            async () =>
            {
                using var json = await GetJsonAsync(client, "/api/v1/klines?symbol=BTCUSDT&interval=1m&limit=10");
                return json.RootElement.GetArrayLength() > 0;
            },
            "enough trades to bucket a 1m candle"
        );

        using var klines = await GetJsonAsync(client, "/api/v1/klines?symbol=BTCUSDT&interval=1m&limit=10");
        klines.RootElement.GetArrayLength().ShouldBeGreaterThanOrEqualTo(1);
        var candle = klines.RootElement.EnumerateArray().First();
        candle.GetArrayLength().ShouldBe(7);
        candle[0].ValueKind.ShouldBe(JsonValueKind.Number, "openTime is an epoch-ms number");
        candle[1].ValueKind.ShouldBe(JsonValueKind.String, "open is a decimal string");
        candle[6].GetInt64().ShouldBe(candle[0].GetInt64() + 60_000 - 1, "closeTime = openTime + interval - 1");

        var badInterval = await client.GetAsync("/api/v1/klines?symbol=BTCUSDT&interval=7m", Ct);
        badInterval.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await badInterval.Content.ReadAsStringAsync(Ct)).ShouldContain("PublicApi.InvalidInterval");
    }

    [Fact]
    public async Task All_v1_responses_carry_the_used_weight_header()
    {
        var response = await api.CreateClient().GetAsync("/api/v1/exchangeInfo", Ct);
        response.Headers.Contains("X-MBX-USED-WEIGHT-1M").ShouldBeTrue();

        // Non-v1 routes are not limited and not stamped.
        var other = await api.CreateClient().GetAsync("/api/trading/pairs", Ct);
        other.Headers.Contains("X-MBX-USED-WEIGHT-1M").ShouldBeFalse();
    }

    private static decimal PriceOf(JsonElement level) =>
        decimal.Parse(level[0].GetString()!, System.Globalization.CultureInfo.InvariantCulture);

    private static bool Descends(List<JsonElement> levels)
    {
        var prices = levels.Select(PriceOf).ToList();
        return prices.Zip(prices.Skip(1)).All(p => p.First > p.Second);
    }

    private static bool Ascends(List<JsonElement> levels)
    {
        var prices = levels.Select(PriceOf).ToList();
        return prices.Zip(prices.Skip(1)).All(p => p.First < p.Second);
    }
}
