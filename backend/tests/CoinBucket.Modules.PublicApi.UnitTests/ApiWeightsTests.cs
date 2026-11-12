using CoinBucket.Modules.PublicApi.Application.RateLimiting;

namespace CoinBucket.Modules.PublicApi.UnitTests;

/// <summary>The route → weight table mirrored into docs/public-api.md (API-003).</summary>
public class ApiWeightsTests
{
    private static readonly IReadOnlyDictionary<string, string?> NoQuery = new Dictionary<string, string?>();

    [Theory]
    [InlineData("GET", "/api/v1/ping", 1)]
    [InlineData("GET", "/api/v1/time", 1)]
    [InlineData("GET", "/api/v1/exchangeInfo", 10)]
    [InlineData("GET", "/api/v1/trades", 10)]
    [InlineData("GET", "/api/v1/klines", 2)]
    [InlineData("GET", "/api/v1/account", 10)]
    [InlineData("GET", "/api/v1/openOrders", 3)]
    [InlineData("GET", "/api/v1/historyOrders", 10)]
    [InlineData("GET", "/api/v1/myTrades", 10)]
    [InlineData("POST", "/api/v1/order", 1)]
    [InlineData("DELETE", "/api/v1/order", 1)]
    [InlineData("DELETE", "/api/v1/openOrders", 10)]
    [InlineData("POST", "/api/v1/userDataStream", 1)]
    [InlineData("PUT", "/api/v1/userDataStream", 1)]
    [InlineData("DELETE", "/api/v1/userDataStream", 1)]
    public void Fixed_routes_have_the_documented_weight(string method, string path, int expected)
    {
        ApiWeights.Resolve(method, path, NoQuery).ShouldBe(expected);
    }

    [Fact]
    public void Depth_costs_10_up_to_50_levels_and_25_at_100()
    {
        foreach (var limit in new[] { "5", "10", "20", "50", null })
        {
            var query = limit is null ? NoQuery : new Dictionary<string, string?> { ["limit"] = limit };
            ApiWeights.Resolve("GET", "/api/v1/depth", query).ShouldBe(ApiWeights.DepthUpTo50);
        }

        ApiWeights
            .Resolve("GET", "/api/v1/depth", new Dictionary<string, string?> { ["limit"] = "100" })
            .ShouldBe(ApiWeights.Depth100);
    }

    [Fact]
    public void Ticker24hr_costs_2_for_one_symbol_and_40_for_all()
    {
        ApiWeights
            .Resolve("GET", "/api/v1/ticker/24hr", new Dictionary<string, string?> { ["symbol"] = "BTCUSDT" })
            .ShouldBe(ApiWeights.Ticker24hSingle);
        ApiWeights.Resolve("GET", "/api/v1/ticker/24hr", NoQuery).ShouldBe(ApiWeights.Ticker24hAll);
    }

    [Fact]
    public void TickerPrice_costs_2_for_selected_symbols_and_4_for_all()
    {
        ApiWeights
            .Resolve("GET", "/api/v1/ticker/price", new Dictionary<string, string?> { ["symbols"] = "BTCUSDT,ETHUSDT" })
            .ShouldBe(ApiWeights.TickerPriceSelected);
        ApiWeights.Resolve("GET", "/api/v1/ticker/price", NoQuery).ShouldBe(ApiWeights.TickerPriceAll);
    }

    [Fact]
    public void Unknown_v1_routes_fall_back_to_the_default_weight()
    {
        ApiWeights.Resolve("GET", "/api/v1/nope", NoQuery).ShouldBe(ApiWeights.Default);
    }
}
