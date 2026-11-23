using System.Net;
using System.Net.Http.Json;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Application.Sync;
using CoinBucket.Modules.Market.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace CoinBucket.IntegrationTests.Market;

/// <summary>
/// LST-004 categories, LST-003 highlights + view tracking and LST-007 FX/currency conversion.
/// Uses the Simulated provider (deterministic categories and fixed FX rates), seeding services explicitly
/// because the background workers are disabled in tests.
/// </summary>
[Collection(ApiCollection.Name)]
public class MarketDiscoveryTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateHttpsClient();
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task SeedCategoriesAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var categories = scope.ServiceProvider.GetRequiredService<CategorySyncService>();
        await categories.SyncCategoriesAsync(Ct);
        await categories.SyncCoinAssignmentsAsync(maxCoins: 20, TimeSpan.FromDays(7), Ct);
    }

    private async Task SeedFxRatesAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var options = scope.ServiceProvider.GetRequiredService<IOptions<MarketDataOptions>>();
        var fx = scope.ServiceProvider.GetRequiredService<FxSyncService>();
        await fx.SyncAsync(
            scope.ServiceProvider.GetRequiredService<IFxRateProvider>(),
            options.Value.Fx.Currencies,
            Ct
        );
    }

    [Fact]
    public async Task Categories_are_listed_with_aggregate_stats()
    {
        await SeedCategoriesAsync();

        var categories = await _client.GetFromJsonAsync<List<CategorySummary>>("/api/market/categories", Ct);

        categories.ShouldNotBeNull();
        categories.ShouldContain(c => c.Id == "layer-1");
        categories.ShouldAllBe(c => c.CoinCount > 0);
        categories.ShouldAllBe(c => c.MarketCap > 0);
        categories.ShouldAllBe(c => c.Currency == "USD");
    }

    [Fact]
    public async Task Category_detail_returns_aggregates_and_coins_or_404()
    {
        await SeedCategoriesAsync();

        var category = await _client.GetFromJsonAsync<CategoryDetail>("/api/market/categories/stablecoins", Ct);

        category.ShouldNotBeNull();
        category.Name.ShouldBe("Stablecoins");
        category.CoinCount.ShouldBeGreaterThanOrEqualTo(2); // tether + usd-coin
        category.Coins.ShouldContain(c => c.Slug == "tether");

        var missing = await _client.GetAsync("/api/market/categories/not-a-category", Ct);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Coins_can_be_filtered_by_category()
    {
        await SeedCategoriesAsync();

        var page = await _client.GetFromJsonAsync<Paged<CoinSummary>>("/api/market/coins?category=stablecoins", Ct);

        page!.Items.ShouldAllBe(c => c.Slug == "tether" || c.Slug == "usd-coin");
    }

    [Fact]
    public async Task Coin_detail_lists_its_categories()
    {
        await SeedCategoriesAsync();

        var coin = await _client.GetFromJsonAsync<CoinDetail>("/api/market/coins/tether", Ct);

        coin!.Categories.ShouldContain(c => c.Id == "stablecoins");
    }

    [Fact]
    public async Task Highlights_return_gainers_losers_and_unknown_view_is_404()
    {
        var highlights = await _client.GetFromJsonAsync<Highlights>("/api/market/highlights", Ct);

        highlights.ShouldNotBeNull();
        highlights.TopGainers.ShouldNotBeEmpty();
        highlights.TopLosers.ShouldNotBeEmpty();

        var gainers = highlights.TopGainers.Select(c => c.Change24hPct!.Value).ToList();
        gainers.ShouldBe([.. gainers.OrderByDescending(x => x)]);

        var losers = highlights.TopLosers.Select(c => c.Change24hPct!.Value).ToList();
        losers.ShouldBe([.. losers.OrderBy(x => x)]);

        var missing = await _client.PostAsync("/api/market/coins/not-a-coin/view", content: null, Ct);
        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Views_make_a_coin_trending()
    {
        for (var i = 0; i < 5; i++)
        {
            var response = await _client.PostAsync("/api/market/coins/litecoin/view", content: null, Ct);
            response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        }

        // Highlights are cached until the next sync; drop the tag so the fresh view counts are read.
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            await scope
                .ServiceProvider.GetRequiredService<Microsoft.Extensions.Caching.Hybrid.HybridCache>()
                .RemoveByTagAsync("market", Ct);
        }

        var highlights = await _client.GetFromJsonAsync<Highlights>("/api/market/highlights", Ct);

        highlights!.Trending.ShouldNotBeEmpty();
        highlights.Trending[0].Slug.ShouldBe("litecoin");
        highlights.Trending[0].Views24h.ShouldNotBeNull().ShouldBeGreaterThanOrEqualTo(5);
    }

    [Fact]
    public async Task Fx_endpoint_lists_supported_currencies_and_rates()
    {
        await SeedFxRatesAsync();

        var fx = await _client.GetFromJsonAsync<FxRates>("/api/market/fx", Ct);

        fx!.BaseCurrency.ShouldBe("USD");
        fx.Rates.Keys.ShouldContain("USD");
        fx.Rates.Keys.ShouldContain("VND");
        fx.Rates["USD"].ShouldBe(1m);
        fx.Rates["VND"].ShouldBeGreaterThan(1000m);
    }

    [Fact]
    public async Task Monetary_fields_are_converted_to_the_requested_currency()
    {
        await SeedFxRatesAsync();

        var usd = await _client.GetFromJsonAsync<Paged<CoinSummary>>("/api/market/coins?search=bitcoin", Ct);
        var vnd = await _client.GetFromJsonAsync<Paged<CoinSummary>>(
            "/api/market/coins?search=bitcoin&currency=VND",
            Ct
        );

        usd!.Items[0].Currency.ShouldBe("USD");
        vnd!.Items[0].Currency.ShouldBe("VND");
        vnd.Items[0].Price.ShouldBe(usd.Items[0].Price * 25_400m, tolerance: 1m);
        vnd.Items[0].MarketCap.ShouldNotBeNull().ShouldBe(usd.Items[0].MarketCap!.Value * 25_400m, tolerance: 1_000m);
    }

    [Fact]
    public async Task Unsupported_currency_returns_a_problem_with_a_stable_code()
    {
        await SeedFxRatesAsync();

        var response = await _client.GetAsync("/api/market/coins?currency=XYZ", Ct);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync(Ct);
        body.ShouldContain("Market.CurrencyNotSupported");
    }

    private sealed record Paged<T>(List<T> Items, int Page, int PageSize, int TotalCount);

    private sealed record CoinSummary(string Slug, decimal Price, decimal? MarketCap, string Currency);

    private sealed record CoinDetail(string Slug, IReadOnlyList<CategoryRef> Categories);

    private sealed record CategoryRef(string Id, string Name);

    private sealed record CategorySummary(string Id, string Name, int CoinCount, decimal MarketCap, string Currency);

    private sealed record CategoryDetail(string Name, int CoinCount, IReadOnlyList<CoinSummaryRef> Coins);

    private sealed record CoinSummaryRef(string Slug);

    private sealed record Highlights(
        List<HighlightCoin> TopGainers,
        List<HighlightCoin> TopLosers,
        List<HighlightCoin> Trending,
        decimal MinVolumeFilter
    );

    private sealed record HighlightCoin(string Slug, decimal? Change24hPct, long? Views24h);

    private sealed record FxRates(string BaseCurrency, Dictionary<string, decimal> Rates);
}
