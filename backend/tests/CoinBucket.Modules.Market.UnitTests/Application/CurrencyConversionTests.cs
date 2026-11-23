using CoinBucket.Modules.Market.Application.Categories;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Application.Global;

namespace CoinBucket.Modules.Market.UnitTests.Application;

/// <summary>Server-side currency conversion (LST-007): every monetary field must be converted, percentages must not.</summary>
public class CurrencyConversionTests
{
    private const decimal Rate = 25_000m;

    private static CoinSummaryDto Summary() =>
        new(
            Guid.NewGuid(),
            "bitcoin",
            "BTC",
            "Bitcoin",
            null,
            1,
            62_000m,
            2.5m,
            1_200_000_000_000m,
            30_000_000_000m,
            19_700_000m,
            DateTimeOffset.UtcNow
        );

    [Fact]
    public void CoinSummary_converts_all_monetary_fields_and_labels_the_currency()
    {
        var converted = Summary().ConvertTo(Rate, "VND");

        converted.Price.ShouldBe(62_000m * Rate);
        converted.MarketCap.ShouldBe(1_200_000_000_000m * Rate);
        converted.Volume24h.ShouldBe(30_000_000_000m * Rate);
        converted.Change24hPct.ShouldBe(2.5m); // percentage: never converted
        converted.CirculatingSupply.ShouldBe(19_700_000m); // coin units: never converted
        converted.Currency.ShouldBe("VND");
    }

    [Fact]
    public void CoinSummary_nullable_monetary_fields_are_converted()
    {
        var detail = new CoinDetailDto(
            Guid.NewGuid(),
            "bitcoin",
            "BTC",
            "Bitcoin",
            null,
            1,
            62_000m,
            null,
            1_000m,
            null,
            null,
            DateTimeOffset.UtcNow,
            63_000m,
            61_000m,
            null,
            null,
            73_000m,
            null,
            []
        );

        var converted = detail.ConvertTo(Rate, "VND");

        converted.High24h.ShouldBe(63_000m * Rate);
        converted.Low24h.ShouldBe(61_000m * Rate);
        converted.Ath.ShouldBe(73_000m * Rate);
        converted.Currency.ShouldBe("VND");
    }

    [Fact]
    public void GlobalStats_converts_totals_but_not_dominance()
    {
        var stats = new GlobalStatsDto(1_000m, 200m, 55.5m, 20, DateTimeOffset.UtcNow);

        var converted = stats.ConvertTo(Rate, "VND");

        converted.TotalMarketCap.ShouldBe(1_000m * Rate);
        converted.TotalVolume24h.ShouldBe(200m * Rate);
        converted.BtcDominancePct.ShouldBe(55.5m);
        converted.Currency.ShouldBe("VND");
    }

    [Fact]
    public void Highlights_converts_every_coin_and_the_volume_filter()
    {
        var coin = new HighlightCoinDto("bitcoin", "BTC", "Bitcoin", null, 1, 100m, -1.2m, 200m, 300m, 42);
        var highlights = new HighlightsDto([coin], [coin], [coin], 1_000_000m);

        var converted = highlights.ConvertTo(Rate, "VND");

        converted.TopGainers[0].Price.ShouldBe(100m * Rate);
        converted.TopLosers[0].MarketCap.ShouldBe(200m * Rate);
        converted.Trending[0].Volume24h.ShouldBe(300m * Rate);
        converted.Trending[0].Views24h.ShouldBe(42);
        converted.MinVolumeFilter.ShouldBe(1_000_000m * Rate);
        converted.Currency.ShouldBe("VND");
    }

    [Fact]
    public void Category_converts_aggregates_and_nested_coins()
    {
        var category = new CategoryDetailDto(
            "layer-1",
            "Layer 1",
            2,
            1_000m,
            500m,
            1.5m,
            [Summary(), Summary()],
            "USD"
        );

        var converted = category.ConvertTo(Rate, "VND");

        converted.MarketCap.ShouldBe(1_000m * Rate);
        converted.Change24hPct.ShouldBe(1.5m);
        converted.Coins.ShouldAllBe(c => c.Currency == "VND");
        converted.Coins.ShouldAllBe(c => c.Price == 62_000m * Rate);
    }

    [Fact]
    public void Sparklines_converts_every_point()
    {
        var sparkline = new SparklinesDto(
            [new SparklineCoinDto("bitcoin", "BTC", [1_700_000_000, 1_700_002_100], [62_000m, 61_000m])],
            7
        );

        var converted = sparkline.ConvertTo(Rate, "VND");

        converted.Coins[0].PricesUsd.ShouldBe([62_000m * Rate, 61_000m * Rate]);
        converted.Currency.ShouldBe("VND");
    }
}
