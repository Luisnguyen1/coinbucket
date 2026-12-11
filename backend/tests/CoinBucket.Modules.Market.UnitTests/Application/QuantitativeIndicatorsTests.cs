using CoinBucket.Modules.Market.Application.Analysis;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.UnitTests.Application;

public class QuantitativeIndicatorsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 11, 18, 0, 0, TimeSpan.Zero);

    private static Coin CreateSampleCoin(
        string slug = "bitcoin",
        decimal priceUsd = 100m,
        decimal? change24hPct = 5.5m,
        decimal? marketCapUsd = 1_000_000_000m,
        decimal? volume24hUsd = 100_000_000m,
        decimal? circulatingSupply = 10_000_000m,
        decimal? totalSupply = 10_000_000m,
        decimal? maxSupply = 21_000_000m,
        decimal? high24hUsd = 105m,
        decimal? low24hUsd = 95m,
        decimal? athUsd = 125m
    ) =>
        Coin.Create(
            slug,
            slug == "bitcoin" ? "BTC" : "ETH",
            slug == "bitcoin" ? "Bitcoin" : "Ethereum",
            new CoinMarketData(
                null,
                slug == "bitcoin" ? 1 : 2,
                priceUsd,
                change24hPct,
                marketCapUsd,
                volume24hUsd,
                circulatingSupply,
                totalSupply,
                maxSupply,
                high24hUsd,
                low24hUsd,
                athUsd,
                Now.AddMonths(-6)
            ),
            Now
        );

    private static List<Candle> BuildCandles(
        IReadOnlyList<decimal> closes,
        long startUnix = 1_700_000_000,
        long step = 3600
    ) =>
        [
            .. closes.Select(
                (close, index) =>
                    new Candle(startUnix + (index * step), close * 0.99m, close * 1.02m, close * 0.98m, close)
            ),
        ];

    [Fact]
    public void Rsi14_returns_insufficient_data_with_fewer_than_15_closes()
    {
        var closes = Enumerable.Range(1, 14).Select(i => (decimal)i).ToList();

        var (rsi, signal) = QuantitativeIndicators.ComputeRsi14(closes);

        rsi.ShouldBeNull();
        signal.ShouldBe("insufficient_data");
    }

    [Fact]
    public void Rsi14_detects_overbought_and_oversold_extremes()
    {
        var rising = Enumerable.Range(1, 20).Select(i => 100m + i * 2m).ToList();
        var (highRsi, highSignal) = QuantitativeIndicators.ComputeRsi14(rising);

        highRsi.ShouldBe(100m);
        highSignal.ShouldBe("overbought");

        var falling = Enumerable.Range(1, 20).Select(i => 200m - i * 2m).ToList();
        var (lowRsi, lowSignal) = QuantitativeIndicators.ComputeRsi14(falling);

        lowRsi.ShouldBe(0m);
        lowSignal.ShouldBe("oversold");
    }

    [Fact]
    public void Macd_requires_at_least_35_closes_and_signals_bullish_on_uptrend()
    {
        var shortCloses = Enumerable.Range(1, 34).Select(i => 100m + i).ToList();
        var insufficient = QuantitativeIndicators.ComputeMacd(shortCloses);
        insufficient.MacdLine.ShouldBeNull();
        insufficient.State.ShouldBe("insufficient_data");

        var uptrend = Enumerable.Range(1, 45).Select(i => 100m + (i * i * 0.1m)).ToList();
        var (line, signal, hist, state) = QuantitativeIndicators.ComputeMacd(uptrend);

        line.ShouldNotBeNull();
        signal.ShouldNotBeNull();
        hist.ShouldNotBeNull();
        hist.Value.ShouldBeGreaterThan(0m);
        state.ShouldBe("bullish");
    }

    [Fact]
    public void Bollinger_bands_and_moving_averages_are_accurate()
    {
        var closes = Enumerable.Range(1, 25).Select(i => 100m + i).ToList();

        var sma7 = QuantitativeIndicators.ComputeSma(closes, 7);
        var sma25 = QuantitativeIndicators.ComputeSma(closes, 25);
        var ema12 = QuantitativeIndicators.ComputeEma(closes, 12);
        var (upper, middle, lower, bandwidth, percentB) = QuantitativeIndicators.ComputeBollingerBands(closes);

        sma7.ShouldBe(122m);
        sma25.ShouldBe(113m);
        ema12.ShouldNotBeNull();
        middle.ShouldBe(115.5m);
        upper.ShouldNotBeNull();
        lower.ShouldNotBeNull();
        upper!.Value.ShouldBeGreaterThan(middle!.Value);
        lower!.Value.ShouldBeLessThan(middle!.Value);
        bandwidth.ShouldNotBeNull();
        bandwidth!.Value.ShouldBeGreaterThan(0m);
        percentB.ShouldNotBeNull();
        percentB!.Value.ShouldBeGreaterThan(0.5m);
    }

    [Fact]
    public void Max_drawdown_period_return_and_volatility_are_computed_correctly()
    {
        var closes = new decimal[] { 100m, 120m, 90m, 110m, 110m };

        var periodReturn = QuantitativeIndicators.ComputePeriodReturnPct(closes);
        var maxDrawdown = QuantitativeIndicators.ComputeMaxDrawdownPct(closes);
        var volatility = QuantitativeIndicators.ComputeAnnualizedVolatilityPct(closes, "1d");
        var sharpe = QuantitativeIndicators.ComputeSharpeLikeRatio(closes, "1d");

        periodReturn.ShouldBe(10m);
        maxDrawdown.ShouldBe(-25m); // 120 -> 90 = -25%
        volatility.ShouldNotBeNull();
        volatility.Value.ShouldBeGreaterThan(0m);
        sharpe.ShouldNotBeNull();
    }

    [Fact]
    public void Analyze_applies_fx_rate_to_monetary_and_price_level_fields_only()
    {
        var closes = Enumerable.Range(1, 40).Select(i => 100m + i).ToList();
        var candles = BuildCandles(closes);
        var coin = CreateSampleCoin(priceUsd: 140m, marketCapUsd: 1_400_000_000m, volume24hUsd: 140_000_000m);

        var usd = QuantitativeIndicators.Analyze(coin, candles, "1h", "USD", 1m, Now);
        var vnd = QuantitativeIndicators.Analyze(coin, candles, "1h", "VND", 25_000m, Now);

        vnd.Currency.ShouldBe("VND");
        vnd.Price.ShouldBe(usd.Price * 25_000m);
        vnd.MarketCap.ShouldBe(usd.MarketCap!.Value * 25_000m);
        vnd.Technical.Sma7.ShouldBe(usd.Technical.Sma7!.Value * 25_000m);
        vnd.Technical.BollingerUpper.ShouldBe(usd.Technical.BollingerUpper!.Value * 25_000m);
        vnd.Technical.SupportLevel.ShouldBe(usd.Technical.SupportLevel!.Value * 25_000m);
        vnd.Technical.Rsi14.ShouldBe(usd.Technical.Rsi14);
        vnd.Quantitative.MaxDrawdownPct.ShouldBe(usd.Quantitative.MaxDrawdownPct);
        vnd.Fundamental.LiquidityRatioPct.ShouldBe(10m);
        vnd.Fundamental.LiquidityTier.ShouldBe("high");
        vnd.Fundamental.AthDrawdownPct.ShouldBe(12m); // (140 - 125) / 125 * 100
        vnd.CompositeScore.ShouldBeInRange(-100, 100);
        vnd.Factors.ShouldNotBeEmpty();
    }

    [Fact]
    public void Correlation_matrix_detects_positive_and_negative_correlation()
    {
        var btcCloses = new decimal[] { 100m, 110m, 105m, 115m, 120m, 130m };
        var ethCloses = new decimal[] { 10m, 11m, 10.5m, 11.5m, 12m, 13m }; // +1.0 correlation with BTC
        var invCloses = new decimal[] { 100m, 90m, 95m, 85m, 80m, 70m }; // negative correlation

        var matrix = QuantitativeIndicators.ComputeCorrelationMatrix([
            ("bitcoin", BuildCandles(btcCloses)),
            ("ethereum", BuildCandles(ethCloses)),
            ("inverse", BuildCandles(invCloses)),
        ]);

        matrix.Count.ShouldBe(9);
        matrix.Single(p => p.SlugA == "bitcoin" && p.SlugB == "bitcoin").Correlation.ShouldBe(1m);
        var btcEth = matrix.Single(p => p.SlugA == "bitcoin" && p.SlugB == "ethereum").Correlation;
        var btcInv = matrix.Single(p => p.SlugA == "bitcoin" && p.SlugB == "inverse").Correlation;

        btcEth.ShouldNotBeNull();
        btcEth.Value.ShouldBeGreaterThan(0.99m);
        btcInv.ShouldNotBeNull();
        btcInv.Value.ShouldBeLessThan(-0.9m);
    }

    [Fact]
    public void Indicator_series_matches_terminal_values_and_scales_macd_by_fx_rate()
    {
        var closes = Enumerable.Range(1, 50).Select(i => 100m + (i * i * 0.1m) + (i % 3)).ToList();
        var candles = BuildCandles(closes);
        var coin = CreateSampleCoin(priceUsd: closes[^1]);

        var usd = QuantitativeIndicators.Analyze(coin, candles, "1h", "USD", 1m, Now);
        var vnd = QuantitativeIndicators.Analyze(coin, candles, "1h", "VND", 25_000m, Now);

        QuantitativeIndicators.ComputeIndicatorSeries([]).ShouldBeEmpty();

        usd.Series.Count.ShouldBe(50);
        usd.Series.Select(p => p.Time).ShouldBe(candles.Select(c => c.Time));

        // RSI(14) requires 15 candles (index 14 onward)
        usd.Series.Take(14).ShouldAllBe(p => p.Rsi14 == null);
        usd.Series.Skip(14).ShouldAllBe(p => p.Rsi14 != null && p.Rsi14 >= 0m && p.Rsi14 <= 100m);

        // MACD line starts at slowPeriod - 1 (index 25); signal/histogram at index 33
        usd.Series.Take(25).ShouldAllBe(p => p.MacdLine == null && p.MacdSignal == null && p.MacdHistogram == null);
        usd.Series.Skip(25)
            .Take(8)
            .ShouldAllBe(p => p.MacdLine != null && p.MacdSignal == null && p.MacdHistogram == null);
        usd.Series.Skip(33).ShouldAllBe(p => p.MacdLine != null && p.MacdSignal != null && p.MacdHistogram != null);

        var lastUsd = usd.Series[^1];
        lastUsd.Rsi14.ShouldBe(usd.Technical.Rsi14);
        lastUsd.MacdLine.ShouldBe(usd.Technical.MacdLine);
        lastUsd.MacdSignal.ShouldBe(usd.Technical.MacdSignal);
        lastUsd.MacdHistogram.ShouldBe(usd.Technical.MacdHistogram);

        var lastVnd = vnd.Series[^1];
        lastVnd.Rsi14.ShouldBe(lastUsd.Rsi14);
        lastVnd.MacdLine.ShouldBe(lastUsd.MacdLine!.Value * 25_000m);
        lastVnd.MacdSignal.ShouldBe(lastUsd.MacdSignal!.Value * 25_000m);
        lastVnd.MacdHistogram.ShouldBe(lastUsd.MacdHistogram!.Value * 25_000m);
    }

    [Theory]
    [InlineData(0, "extreme_fear")]
    [InlineData(20, "extreme_fear")]
    [InlineData(21, "fear")]
    [InlineData(40, "fear")]
    [InlineData(41, "neutral")]
    [InlineData(60, "neutral")]
    [InlineData(61, "greed")]
    [InlineData(80, "greed")]
    [InlineData(81, "extreme_greed")]
    [InlineData(100, "extreme_greed")]
    public void Sentiment_regime_maps_threshold_boundaries(int index, string expectedRegime)
    {
        QuantitativeIndicators.GetSentimentRegime(index).ShouldBe(expectedRegime);
    }

    [Fact]
    public void ComputeMarketSentiment_scores_bullish_bearish_and_fallback_regimes()
    {
        var (bullIndex, bullRegime, bullBreakdown) = QuantitativeIndicators.ComputeMarketSentiment(
            totalCoins: 100,
            advancersPct: 85m,
            btcRsi14: 75m,
            btcChange24hPct: 6m,
            marketWeightedChange24hPct: 5m,
            btcVolatilityPct: 20m,
            totalMarketCapUsd: 2_000_000_000_000m,
            totalVolume24hUsd: 200_000_000_000m
        );

        bullIndex.ShouldBeGreaterThan(80);
        bullRegime.ShouldBe("extreme_greed");
        bullBreakdown.BreadthScore.ShouldBe(85);
        bullBreakdown.MomentumScore.ShouldBe(75);
        bullBreakdown.StabilityScore.ShouldBe(87);
        bullBreakdown.LiquidityScore.ShouldBe(100);
        bullBreakdown.BtcRsi14.ShouldBe(75m);
        bullBreakdown.BtcVolatilityPct.ShouldBe(20m);

        var (bearIndex, bearRegime, bearBreakdown) = QuantitativeIndicators.ComputeMarketSentiment(
            totalCoins: 100,
            advancersPct: 10m,
            btcRsi14: 18m,
            btcChange24hPct: -8m,
            marketWeightedChange24hPct: -7m,
            btcVolatilityPct: 140m,
            totalMarketCapUsd: 2_000_000_000_000m,
            totalVolume24hUsd: 20_000_000_000m
        );

        bearIndex.ShouldBeLessThanOrEqualTo(20);
        bearRegime.ShouldBe("extreme_fear");
        bearBreakdown.StabilityScore.ShouldBe(7);
        bearBreakdown.LiquidityScore.ShouldBe(10);

        var (fallbackIndex, fallbackRegime, fallbackBreakdown) = QuantitativeIndicators.ComputeMarketSentiment(
            totalCoins: 50,
            advancersPct: 50m,
            btcRsi14: null,
            btcChange24hPct: 0m,
            marketWeightedChange24hPct: 0m,
            btcVolatilityPct: null,
            totalMarketCapUsd: 1_000_000_000m,
            totalVolume24hUsd: 50_000_000m
        );

        fallbackIndex.ShouldBe(50);
        fallbackRegime.ShouldBe("neutral");
        fallbackBreakdown.MomentumScore.ShouldBe(50);
        fallbackBreakdown.StabilityScore.ShouldBe(50);
        fallbackBreakdown.LiquidityScore.ShouldBe(50);
    }
}
