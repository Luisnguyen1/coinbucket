using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests.Market;

/// <summary>LST-006 sparklines and MKT-006 candles served from the continuous aggregates.</summary>
[Collection(ApiCollection.Name)]
public class MarketSparklineAndCandleTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateHttpsClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Sparklines_return_a_compact_series_per_coin()
    {
        var sparklines = await _client.GetFromJsonAsync<Sparklines>(
            "/api/market/sparklines?slugs=bitcoin,ethereum&days=7",
            Ct
        );

        sparklines.ShouldNotBeNull();
        sparklines.Days.ShouldBe(7);
        sparklines.Currency.ShouldBe("USD");
        sparklines.Coins.ShouldContain(s =>
            s.Slug == "bitcoin" && s.Times.Length > 0 && s.PricesUsd.Length == s.Times.Length
        );
        sparklines.Coins.ShouldContain(s => s.Slug == "ethereum");
    }

    [Fact]
    public async Task Sparklines_unknown_slugs_yield_an_empty_series()
    {
        var sparklines = await _client.GetFromJsonAsync<Sparklines>(
            "/api/market/sparklines?slugs=not-a-coin&days=7",
            Ct
        );

        sparklines!.Coins.ShouldNotBeNull();
        sparklines.Coins.ShouldBeEmpty();
    }

    [Fact]
    public async Task Sparklines_reject_invalid_input()
    {
        var badDays = await _client.GetAsync("/api/market/sparklines?slugs=bitcoin&days=5", Ct);
        badDays.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var tooMany = await _client.GetAsync(
            "/api/market/sparklines?slugs=" + string.Join(",", Enumerable.Range(0, 11).Select(i => $"coin{i}")),
            Ct
        );
        tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("1h")]
    [InlineData("1d")]
    public async Task Candles_for_aggregated_intervals_are_served_from_the_continuous_aggregates(string interval)
    {
        var candles = await _client.GetFromJsonAsync<List<CandleRow>>(
            $"/api/market/coins/bitcoin/candles?interval={interval}&limit=10",
            Ct
        );

        candles.ShouldNotBeNull();
        candles.Count.ShouldBeGreaterThan(0);
        candles.ShouldAllBe(c => c.Low <= c.Open && c.Open <= c.High && c.Low <= c.Close && c.Close <= c.High);
        candles.Select(c => c.Time).ShouldBeInOrder();
    }

    private sealed record Sparklines(int Days, string Currency, List<SparklineCoin> Coins);

    private sealed record SparklineCoin(string Slug, long[] Times, decimal[] PricesUsd);

    private sealed record CandleRow(long Time, decimal Open, decimal High, decimal Low, decimal Close);
}
