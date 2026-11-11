using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CoinBucket.Modules.Market.Application.Abstractions;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.Infrastructure.Providers;

/// <summary>Market data from the CoinGecko public API. Docs: https://docs.coingecko.com/reference/introduction</summary>
internal sealed class CoinGeckoMarketDataProvider(HttpClient httpClient) : IMarketDataProvider
{
    // Values beyond numeric(38,18) range (or absurd token supplies) are treated as unknown.
    private const double MaxStorableValue = 1e19;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    };

    // The free tier allows roughly 5-30 calls per minute.
    public TimeSpan HistoryRequestDelay => TimeSpan.FromSeconds(3);

    public async Task<IReadOnlyList<ProviderCoinQuote>> GetTopCoinsAsync(int count, CancellationToken cancellationToken)
    {
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"coins/markets?vs_currency=usd&order=market_cap_desc&per_page={count}&page=1&price_change_percentage=24h"
        );
        var markets =
            await httpClient.GetFromJsonAsync<List<CoinGeckoMarket>>(url, JsonOptions, cancellationToken) ?? [];

        return markets
            .Where(m => m.CurrentPrice is >= 0 and < MaxStorableValue)
            .Select(m => new ProviderCoinQuote(
                m.Id,
                m.Symbol,
                m.Name,
                new CoinMarketData(
                    m.Image,
                    m.MarketCapRank,
                    ToDecimal(m.CurrentPrice)!.Value,
                    ToDecimal(m.PriceChangePercentage24h),
                    ToDecimal(m.MarketCap),
                    ToDecimal(m.TotalVolume),
                    ToDecimal(m.CirculatingSupply),
                    ToDecimal(m.TotalSupply),
                    ToDecimal(m.MaxSupply),
                    ToDecimal(m.High24h),
                    ToDecimal(m.Low24h),
                    ToDecimal(m.Ath),
                    m.AthDate
                )
            ))
            .ToList();
    }

    public async Task<IReadOnlyList<PricePoint>> GetPriceHistoryAsync(
        string externalId,
        int days,
        CancellationToken cancellationToken
    )
    {
        var url = string.Create(
            CultureInfo.InvariantCulture,
            $"coins/{Uri.EscapeDataString(externalId)}/market_chart?vs_currency=usd&days={days}"
        );
        var chart = await httpClient.GetFromJsonAsync<CoinGeckoMarketChart>(url, JsonOptions, cancellationToken);

        return (chart?.Prices ?? [])
            .Where(p => p.Length == 2 && p[1] is >= 0 and < MaxStorableValue)
            .Select(p => new PricePoint(DateTimeOffset.FromUnixTimeMilliseconds((long)p[0]), (decimal)p[1]))
            .ToList();
    }

    public async Task<IReadOnlyList<ProviderCategory>> GetCategoriesAsync(CancellationToken cancellationToken)
    {
        var categories =
            await httpClient.GetFromJsonAsync<List<CoinGeckoCategoryList>>(
                "coins/categories/list",
                JsonOptions,
                cancellationToken
            ) ?? [];

        return categories
            .Select(c => new ProviderCategory(c.CategoryId, c.Name))
            .Where(c => !string.IsNullOrWhiteSpace(c.ExternalId))
            .ToList();
    }

    public async Task<IReadOnlyList<string>> GetCoinCategoryIdsAsync(
        string externalId,
        CancellationToken cancellationToken
    )
    {
        var url =
            $"coins/{Uri.EscapeDataString(externalId)}"
            + "?localization=false&tickers=false&market_data=false&community_data=false&developer_data=false&sparkline=false";
        var coin = await httpClient.GetFromJsonAsync<CoinGeckoCoinDetail>(url, JsonOptions, cancellationToken);
        return coin?.Categories ?? [];
    }

    private static decimal? ToDecimal(double? value) =>
        value is { } v && double.IsFinite(v) && Math.Abs(v) < MaxStorableValue ? (decimal)v : null;

    private sealed record CoinGeckoMarket(
        string Id,
        string Symbol,
        string Name,
        string? Image,
        double? CurrentPrice,
        double? MarketCap,
        int? MarketCapRank,
        double? TotalVolume,
        [property: JsonPropertyName("high_24h")] double? High24h,
        [property: JsonPropertyName("low_24h")] double? Low24h,
        [property: JsonPropertyName("price_change_percentage_24h")] double? PriceChangePercentage24h,
        double? CirculatingSupply,
        double? TotalSupply,
        double? MaxSupply,
        double? Ath,
        DateTimeOffset? AthDate
    );

    private sealed record CoinGeckoMarketChart(double[][] Prices);

    private sealed record CoinGeckoCategoryList(
        [property: JsonPropertyName("category_id")] string CategoryId,
        string Name
    );

    private sealed record CoinGeckoCoinDetail(string[]? Categories);
}
