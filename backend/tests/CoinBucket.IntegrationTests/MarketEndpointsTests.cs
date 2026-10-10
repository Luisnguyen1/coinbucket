using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;

namespace CoinBucket.IntegrationTests;

[Collection(ApiCollection.Name)]
public class MarketEndpointsTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateHttpsClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_ready_reports_healthy_dependencies()
    {
        var response = await _client.GetAsync("/health/ready", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Coins_are_listed_by_rank_with_paging()
    {
        var page = await _client.GetFromJsonAsync<Paged<CoinSummary>>("/api/market/coins?pageSize=5", Ct);

        page.ShouldNotBeNull();
        page.Items.Count.ShouldBe(5);
        page.TotalCount.ShouldBe(20);
        page.Items.Select(c => c.Rank).ShouldBeInOrder();
    }

    [Fact]
    public async Task Coins_can_be_searched_by_symbol()
    {
        var page = await _client.GetFromJsonAsync<Paged<CoinSummary>>("/api/market/coins?search=eth", Ct);

        page!.Items.ShouldContain(c => c.Slug == "ethereum");
    }

    [Fact]
    public async Task Invalid_sort_returns_validation_problem()
    {
        var response = await _client.GetAsync("/api/market/coins?sort=nope", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync(Ct)).ShouldContain("sort");
    }

    [Fact]
    public async Task Coin_detail_returns_coin_or_404()
    {
        var coin = await _client.GetFromJsonAsync<CoinSummary>("/api/market/coins/bitcoin", Ct);
        coin!.Symbol.ShouldBe("BTC");

        var missing = await _client.GetAsync("/api/market/coins/not-a-coin", Ct);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Candles_are_aggregated_from_backfilled_ticks()
    {
        var candles = await _client.GetFromJsonAsync<List<CandleRow>>(
            "/api/market/coins/bitcoin/candles?interval=1h&limit=24",
            Ct
        );

        candles.ShouldNotBeNull();
        candles.Count.ShouldBeGreaterThan(10);
        candles.ShouldAllBe(c => c.Low <= c.Open && c.Open <= c.High && c.Low <= c.Close && c.Close <= c.High);
        candles.Select(c => c.Time).ShouldBeInOrder();
    }

    [Fact]
    public async Task Global_stats_aggregate_tracked_coins()
    {
        var stats = await _client.GetFromJsonAsync<GlobalStats>("/api/market/global", Ct);

        stats!.ActiveCoins.ShouldBe(20);
        stats.TotalMarketCapUsd.ShouldBeGreaterThan(0);
        stats.BtcDominancePct.ShouldNotBeNull();
    }

    private sealed record Paged<T>(List<T> Items, int Page, int PageSize, int TotalCount);

    private sealed record CoinSummary(string Slug, string Symbol, int? Rank, decimal PriceUsd);

    private sealed record CandleRow(long Time, decimal Open, decimal High, decimal Low, decimal Close);

    private sealed record GlobalStats(decimal TotalMarketCapUsd, decimal? BtcDominancePct, int ActiveCoins);
}
