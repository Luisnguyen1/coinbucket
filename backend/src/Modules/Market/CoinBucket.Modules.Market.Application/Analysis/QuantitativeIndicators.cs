using System.Globalization;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.Application.Analysis;

/// <summary>
/// Pure mathematical calculator for technical, quantitative risk, fundamental, and cross-asset correlation
/// indicators over ascending OHLC candles and market snapshots.
/// </summary>
public static class QuantitativeIndicators
{
    private const int RsiPeriod = 14;
    private const int SupportResistanceLookback = 30;
    private const decimal MaxRepresentable = 1_000_000_000_000_000_000_000_000m;

    /// <summary>Computes a complete multi-factor quantitative, technical, and fundamental analysis for a coin.</summary>
    public static CoinAnalysisDto Analyze(
        Coin coin,
        IReadOnlyList<Candle> candles,
        string interval,
        string currency,
        decimal fxRate,
        DateTimeOffset computedAt
    )
    {
        var ordered = candles.OrderBy(c => c.Time).ToList();
        var closes = ordered.Select(c => c.Close).ToList();

        var (rsi14, rsiSignal) = ComputeRsi14(closes);
        var sma7Usd = ComputeSma(closes, 7);
        var sma25Usd = ComputeSma(closes, 25);
        var ema12Usd = ComputeEma(closes, 12);
        var ema26Usd = ComputeEma(closes, 26);
        var (macdLineUsd, macdSignalUsd, macdHistogramUsd, macdState) = ComputeMacd(closes);
        var (bbUpperUsd, bbMiddleUsd, bbLowerUsd, bbBandwidthPct, bbPercentB) = ComputeBollingerBands(closes);

        decimal? supportUsd = null;
        decimal? resistanceUsd = null;
        if (ordered.Count > 0)
        {
            var start = Math.Max(0, ordered.Count - SupportResistanceLookback);
            var slice = ordered.Skip(start).ToList();
            supportUsd = slice.Min(c => c.Low);
            resistanceUsd = slice.Max(c => c.High);
        }

        var technical = new TechnicalIndicatorsDto(
            rsi14,
            rsiSignal,
            ScalePrice(sma7Usd, fxRate),
            ScalePrice(sma25Usd, fxRate),
            ScalePrice(ema12Usd, fxRate),
            ScalePrice(ema26Usd, fxRate),
            ScalePrice(macdLineUsd, fxRate),
            ScalePrice(macdSignalUsd, fxRate),
            ScalePrice(macdHistogramUsd, fxRate),
            macdState,
            ScalePrice(bbUpperUsd, fxRate),
            ScalePrice(bbMiddleUsd, fxRate),
            ScalePrice(bbLowerUsd, fxRate),
            bbBandwidthPct,
            bbPercentB,
            ScalePrice(supportUsd, fxRate),
            ScalePrice(resistanceUsd, fxRate)
        );

        decimal? range24hPct =
            coin.High24hUsd is { } high24 && coin.Low24hUsd is { } low24 && low24 > 0m
                ? Math.Round((high24 - low24) / low24 * 100m, 2)
                : null;

        var quantitative = new QuantitativeMetricsDto(
            ComputePeriodReturnPct(closes),
            ComputeAnnualizedVolatilityPct(closes, interval),
            ComputeMaxDrawdownPct(closes),
            ComputeSharpeLikeRatio(closes, interval),
            range24hPct
        );

        var fundamental = ComputeFundamentals(coin, fxRate);

        var price = coin.PriceUsd * fxRate;
        var marketCap = coin.MarketCapUsd * fxRate;
        var volume24h = coin.Volume24hUsd * fxRate;

        var (compositeScore, trendSignal, factors) = ScoreCoin(price, coin.Change24hPct, technical, fundamental);
        var series = ComputeIndicatorSeriesOrdered(ordered, closes, fxRate);

        return new CoinAnalysisDto(
            coin.Slug,
            coin.Symbol,
            coin.Name,
            interval,
            ordered.Count,
            currency,
            price,
            coin.Change24hPct,
            marketCap,
            volume24h,
            technical,
            quantitative,
            fundamental,
            compositeScore,
            trendSignal,
            factors,
            computedAt
        )
        {
            Series = series,
        };
    }

    /// <summary>Computes aligned RSI(14) and MACD(12,26,9) series across ascending candles.</summary>
    public static IReadOnlyList<IndicatorSeriesPointDto> ComputeIndicatorSeries(
        IReadOnlyList<Candle> candles,
        decimal fxRate = 1m
    )
    {
        if (candles.Count == 0)
        {
            return [];
        }

        var ordered = candles.OrderBy(c => c.Time).ToList();
        var closes = ordered.Select(c => c.Close).ToList();
        return ComputeIndicatorSeriesOrdered(ordered, closes, fxRate);
    }

    private static IReadOnlyList<IndicatorSeriesPointDto> ComputeIndicatorSeriesOrdered(
        IReadOnlyList<Candle> ordered,
        IReadOnlyList<decimal> closes,
        decimal fxRate
    )
    {
        if (ordered.Count == 0)
        {
            return [];
        }

        var rsiSeries = ComputeRsi14Series(closes);
        var (macdLine, macdSignal, macdHistogram) = ComputeMacdSeriesInternal(closes);

        var points = new List<IndicatorSeriesPointDto>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            points.Add(
                new IndicatorSeriesPointDto(
                    ordered[i].Time,
                    rsiSeries[i],
                    ScalePrice(macdLine[i], fxRate),
                    ScalePrice(macdSignal[i], fxRate),
                    ScalePrice(macdHistogram[i], fxRate)
                )
            );
        }

        return points;
    }

    /// <summary>Wilder's smoothed 14-period RSI over ascending closes (requires at least 15 candles).</summary>
    public static (decimal? Rsi14, string Signal) ComputeRsi14(IReadOnlyList<decimal> closes)
    {
        var series = ComputeRsi14Series(closes);
        var rsi = series.Length > 0 ? series[^1] : null;
        if (rsi is null)
        {
            return (null, "insufficient_data");
        }

        var signal = rsi.Value switch
        {
            <= 30m => "oversold",
            >= 70m => "overbought",
            _ => "neutral",
        };

        return (rsi.Value, signal);
    }

    /// <summary>Wilder's smoothed 14-period RSI series aligned by index with <paramref name="closes"/>.</summary>
    public static decimal?[] ComputeRsi14Series(IReadOnlyList<decimal> closes)
    {
        var result = new decimal?[closes.Count];
        if (closes.Count < RsiPeriod + 1)
        {
            return result;
        }

        decimal sumGain = 0m;
        decimal sumLoss = 0m;

        for (var i = 1; i <= RsiPeriod; i++)
        {
            var delta = closes[i] - closes[i - 1];
            if (delta > 0m)
            {
                sumGain += delta;
            }
            else if (delta < 0m)
            {
                sumLoss += -delta;
            }
        }

        var avgGain = sumGain / RsiPeriod;
        var avgLoss = sumLoss / RsiPeriod;
        result[RsiPeriod] = CalculateRsiValue(avgGain, avgLoss);

        for (var i = RsiPeriod + 1; i < closes.Count; i++)
        {
            var delta = closes[i] - closes[i - 1];
            var gain = delta > 0m ? delta : 0m;
            var loss = delta < 0m ? -delta : 0m;

            avgGain = ((avgGain * (RsiPeriod - 1)) + gain) / RsiPeriod;
            avgLoss = ((avgLoss * (RsiPeriod - 1)) + loss) / RsiPeriod;
            result[i] = CalculateRsiValue(avgGain, avgLoss);
        }

        return result;
    }

    private static decimal CalculateRsiValue(decimal avgGain, decimal avgLoss)
    {
        decimal rsi;
        if (avgLoss == 0m && avgGain == 0m)
        {
            rsi = 50m;
        }
        else if (avgLoss == 0m)
        {
            rsi = 100m;
        }
        else
        {
            var rs = avgGain / avgLoss;
            rsi = 100m - (100m / (1m + rs));
        }

        return Math.Round(Math.Clamp(rsi, 0m, 100m), 2);
    }

    public static decimal? ComputeSma(IReadOnlyList<decimal> closes, int period)
    {
        if (period <= 0 || closes.Count < period)
        {
            return null;
        }

        decimal sum = 0m;
        for (var i = closes.Count - period; i < closes.Count; i++)
        {
            sum += closes[i];
        }

        return sum / period;
    }

    public static decimal? ComputeEma(IReadOnlyList<decimal> closes, int period)
    {
        if (period <= 0 || closes.Count < period)
        {
            return null;
        }

        decimal sum = 0m;
        for (var i = 0; i < period; i++)
        {
            sum += closes[i];
        }

        var ema = sum / period;
        var k = 2m / (period + 1);

        for (var i = period; i < closes.Count; i++)
        {
            ema = (closes[i] * k) + (ema * (1m - k));
        }

        return ema;
    }

    /// <summary>MACD (12, 26, 9) over ascending closes (requires at least 35 candles).</summary>
    public static (decimal? MacdLine, decimal? MacdSignal, decimal? MacdHistogram, string State) ComputeMacd(
        IReadOnlyList<decimal> closes
    )
    {
        const int slowPeriod = 26;
        const int signalPeriod = 9;
        const int minRequired = slowPeriod + signalPeriod; // 35

        if (closes.Count < minRequired)
        {
            return (null, null, null, "insufficient_data");
        }

        var (lineSeries, signalSeries, histogramSeries) = ComputeMacdSeriesInternal(closes);
        var macdLine = lineSeries[^1]!.Value;
        var macdSignal = signalSeries[^1]!.Value;
        var histogram = histogramSeries[^1]!.Value;

        var state =
            histogram > 0m && macdLine > macdSignal ? "bullish"
            : histogram < 0m ? "bearish"
            : "neutral";

        return (macdLine, macdSignal, histogram, state);
    }

    private static (decimal?[] Line, decimal?[] Signal, decimal?[] Histogram) ComputeMacdSeriesInternal(
        IReadOnlyList<decimal> closes
    )
    {
        const int fastPeriod = 12;
        const int slowPeriod = 26;
        const int signalPeriod = 9;

        var count = closes.Count;
        var lineSeries = new decimal?[count];
        var signalSeries = new decimal?[count];
        var histogramSeries = new decimal?[count];

        if (count < slowPeriod)
        {
            return (lineSeries, signalSeries, histogramSeries);
        }

        var ema12Series = ComputeEmaSeries(closes, fastPeriod);
        var ema26Series = ComputeEmaSeries(closes, slowPeriod);

        var macdValues = new List<decimal>(count - slowPeriod + 1);
        for (var i = slowPeriod - 1; i < count; i++)
        {
            var macd = ema12Series[i]!.Value - ema26Series[i]!.Value;
            lineSeries[i] = macd;
            macdValues.Add(macd);
        }

        var macdSignalEma = ComputeEmaSeries(macdValues, signalPeriod);
        for (var m = 0; m < macdValues.Count; m++)
        {
            var signal = macdSignalEma[m];
            if (signal is not null)
            {
                var idx = (slowPeriod - 1) + m;
                signalSeries[idx] = signal;
                histogramSeries[idx] = macdValues[m] - signal.Value;
            }
        }

        return (lineSeries, signalSeries, histogramSeries);
    }

    public static (
        decimal? Upper,
        decimal? Middle,
        decimal? Lower,
        decimal? BandwidthPct,
        decimal? PercentB
    ) ComputeBollingerBands(IReadOnlyList<decimal> closes, int period = 20, decimal multiplier = 2m)
    {
        if (period <= 0 || closes.Count < period)
        {
            return (null, null, null, null, null);
        }

        var start = closes.Count - period;
        var middle = ComputeSma(closes, period)!.Value;
        var middleDouble = (double)middle;

        double sumSq = 0d;
        for (var i = start; i < closes.Count; i++)
        {
            var diff = (double)closes[i] - middleDouble;
            sumSq += diff * diff;
        }

        var stdDev = ToSafeDecimal(Math.Sqrt(sumSq / period));
        if (stdDev is null)
        {
            return (null, null, null, null, null);
        }

        var upper = middle + (multiplier * stdDev.Value);
        var lower = middle - (multiplier * stdDev.Value);
        var width = upper - lower;

        decimal? bandwidthPct = middle > 0m ? Math.Round(width / middle * 100m, 2) : null;
        decimal? percentB = width > 0m ? Math.Round((closes[^1] - lower) / width, 4) : null;

        return (upper, middle, lower, bandwidthPct, percentB);
    }

    public static decimal? ComputePeriodReturnPct(IReadOnlyList<decimal> closes)
    {
        if (closes.Count < 2 || closes[0] <= 0m)
        {
            return null;
        }

        return Math.Round((closes[^1] - closes[0]) / closes[0] * 100m, 2);
    }

    public static decimal? ComputeAnnualizedVolatilityPct(IReadOnlyList<decimal> closes, string interval)
    {
        var logReturns = ComputeLogReturns(closes);
        if (logReturns.Count < 2)
        {
            return null;
        }

        var (_, stdDev) = MeanAndSampleStdDev(logReturns);
        if (!double.IsFinite(stdDev))
        {
            return null;
        }

        var annualized = stdDev * Math.Sqrt(GetPeriodsPerYear(interval)) * 100d;
        var dec = ToSafeDecimal(annualized);
        return dec is null ? null : Math.Round(dec.Value, 2);
    }

    /// <summary>
    /// Maximum peak-to-trough percentage drop across closes, expressed as a negative (or zero) percentage
    /// consistently with <c>AthDrawdownPct</c> (e.g. -12.45 means a 12.45% drawdown from peak).
    /// </summary>
    public static decimal? ComputeMaxDrawdownPct(IReadOnlyList<decimal> closes)
    {
        if (closes.Count < 2)
        {
            return null;
        }

        var peak = closes[0];
        var maxDrawdown = 0m;

        for (var i = 1; i < closes.Count; i++)
        {
            var price = closes[i];
            if (price > peak)
            {
                peak = price;
                continue;
            }

            if (peak > 0m)
            {
                var drawdown = (price - peak) / peak * 100m;
                if (drawdown < maxDrawdown)
                {
                    maxDrawdown = drawdown;
                }
            }
        }

        return Math.Round(maxDrawdown, 2);
    }

    public static decimal? ComputeSharpeLikeRatio(IReadOnlyList<decimal> closes, string interval)
    {
        var logReturns = ComputeLogReturns(closes);
        if (logReturns.Count < 2)
        {
            return null;
        }

        var (mean, stdDev) = MeanAndSampleStdDev(logReturns);
        if (!double.IsFinite(stdDev) || stdDev <= 1e-12d)
        {
            return null;
        }

        var sharpe = (mean / stdDev) * Math.Sqrt(GetPeriodsPerYear(interval));
        var clamped = Math.Clamp(sharpe, -99.99d, 99.99d);
        var dec = ToSafeDecimal(clamped);
        return dec is null ? null : Math.Round(dec.Value, 2);
    }

    /// <summary>Builds normalized (% return and base-100) comparison series from ascending candles.</summary>
    public static ComparisonSeriesDto BuildComparisonSeries(Coin coin, IReadOnlyList<Candle> candles, decimal fxRate)
    {
        var ordered = candles.OrderBy(c => c.Time).ToList();
        if (ordered.Count == 0)
        {
            return new ComparisonSeriesDto(coin.Slug, coin.Symbol, coin.Name, []);
        }

        var basePrice = ordered[0].Close * fxRate;
        var points = new List<ComparisonPointDto>(ordered.Count);

        foreach (var candle in ordered)
        {
            var price = candle.Close * fxRate;
            var pctReturn = basePrice > 0m ? Math.Round((price - basePrice) / basePrice * 100m, 2) : 0m;
            var base100 = basePrice > 0m ? Math.Round(price / basePrice * 100m, 2) : 100m;
            points.Add(new ComparisonPointDto(candle.Time, price, pctReturn, base100));
        }

        return new ComparisonSeriesDto(coin.Slug, coin.Symbol, coin.Name, points);
    }

    /// <summary>
    /// Aligns overlapping timestamps across coins, computes log returns, and produces an N x N Pearson correlation matrix.
    /// </summary>
    public static IReadOnlyList<CorrelationPairDto> ComputeCorrelationMatrix(
        IReadOnlyList<(string Slug, IReadOnlyList<Candle> Candles)> series
    )
    {
        var maps = series
            .Select(s => (s.Slug, ByTime: s.Candles.GroupBy(c => c.Time).ToDictionary(g => g.Key, g => g.Last().Close)))
            .ToList();

        var pairs = new List<CorrelationPairDto>(maps.Count * maps.Count);

        for (var i = 0; i < maps.Count; i++)
        {
            for (var j = 0; j < maps.Count; j++)
            {
                if (i == j)
                {
                    pairs.Add(new CorrelationPairDto(maps[i].Slug, maps[j].Slug, 1m));
                    continue;
                }

                var corr = ComputePairwiseCorrelation(maps[i].ByTime, maps[j].ByTime);
                pairs.Add(new CorrelationPairDto(maps[i].Slug, maps[j].Slug, corr));
            }
        }

        return pairs;
    }

    private static decimal? ComputePairwiseCorrelation(
        Dictionary<long, decimal> aByTime,
        Dictionary<long, decimal> bByTime
    )
    {
        var commonTimes = aByTime.Keys.Where(bByTime.ContainsKey).OrderBy(t => t).ToList();
        if (commonTimes.Count < 3)
        {
            return null;
        }

        var returnsA = new List<double>(commonTimes.Count - 1);
        var returnsB = new List<double>(commonTimes.Count - 1);

        for (var k = 1; k < commonTimes.Count; k++)
        {
            var tPrev = commonTimes[k - 1];
            var tCurr = commonTimes[k];

            var aPrev = aByTime[tPrev];
            var aCurr = aByTime[tCurr];
            var bPrev = bByTime[tPrev];
            var bCurr = bByTime[tCurr];

            if (aPrev <= 0m || aCurr <= 0m || bPrev <= 0m || bCurr <= 0m)
            {
                continue;
            }

            var rA = Math.Log((double)(aCurr / aPrev));
            var rB = Math.Log((double)(bCurr / bPrev));
            if (double.IsFinite(rA) && double.IsFinite(rB))
            {
                returnsA.Add(rA);
                returnsB.Add(rB);
            }
        }

        if (returnsA.Count < 2)
        {
            return null;
        }

        var meanA = returnsA.Average();
        var meanB = returnsB.Average();

        double cov = 0d;
        double varA = 0d;
        double varB = 0d;

        for (var k = 0; k < returnsA.Count; k++)
        {
            var da = returnsA[k] - meanA;
            var db = returnsB[k] - meanB;
            cov += da * db;
            varA += da * da;
            varB += db * db;
        }

        var denom = Math.Sqrt(varA * varB);
        if (!double.IsFinite(denom) || denom <= 1e-12d)
        {
            return null;
        }

        var corr = Math.Clamp(cov / denom, -1d, 1d);
        var dec = ToSafeDecimal(corr);
        return dec is null ? null : Math.Round(dec.Value, 4);
    }

    private static FundamentalMetricsDto ComputeFundamentals(Coin coin, decimal fxRate)
    {
        decimal? liquidityRatioPct =
            coin.MarketCapUsd is > 0m && coin.Volume24hUsd is >= 0m
                ? Math.Round(coin.Volume24hUsd.Value / coin.MarketCapUsd.Value * 100m, 2)
                : null;

        var liquidityTier = liquidityRatioPct switch
        {
            >= 8m => "high",
            >= 2m => "moderate",
            > 0m => "low",
            _ => "unknown",
        };

        var totalReferenceSupply = coin.MaxSupply ?? coin.TotalSupply;
        decimal? circulatingSupplyPct =
            coin.CirculatingSupply is >= 0m && totalReferenceSupply is > 0m
                ? Math.Round(coin.CirculatingSupply.Value / totalReferenceSupply.Value * 100m, 2)
                : null;

        var fdvSupply = coin.MaxSupply ?? coin.TotalSupply ?? coin.CirculatingSupply;
        decimal? fdvUsd = fdvSupply is { } supply ? coin.PriceUsd * supply : null;
        decimal? fdvToMcapRatio =
            fdvUsd is not null && coin.MarketCapUsd is > 0m
                ? Math.Round(fdvUsd.Value / coin.MarketCapUsd.Value, 2)
                : null;

        decimal? athDrawdownPct = coin.AthUsd is > 0m
            ? Math.Round((coin.PriceUsd - coin.AthUsd.Value) / coin.AthUsd.Value * 100m, 2)
            : null;

        return new FundamentalMetricsDto(
            coin.Rank,
            liquidityRatioPct,
            liquidityTier,
            coin.CirculatingSupply,
            coin.TotalSupply,
            coin.MaxSupply,
            circulatingSupplyPct,
            ScalePrice(fdvUsd, fxRate),
            fdvToMcapRatio,
            ScalePrice(coin.AthUsd, fxRate),
            athDrawdownPct
        );
    }

    private static (int CompositeScore, string TrendSignal, IReadOnlyList<AnalysisFactorDto> Factors) ScoreCoin(
        decimal price,
        decimal? change24hPct,
        TechnicalIndicatorsDto technical,
        FundamentalMetricsDto fundamental
    )
    {
        var score = 0;
        var factors = new List<AnalysisFactorDto>();

        // 1. RSI-14
        if (technical.Rsi14 is { } rsi)
        {
            var (pts, impact) = rsi switch
            {
                <= 30m => (10, "bullish"),
                > 30m and <= 45m => (-10, "bearish"),
                > 45m and < 55m => (0, "neutral"),
                >= 55m and < 70m => (15, "bullish"),
                _ => (-15, "bearish"),
            };
            score += pts;
            factors.Add(
                new AnalysisFactorDto(
                    "rsi14",
                    "RSI (14)",
                    impact,
                    string.Create(CultureInfo.InvariantCulture, $"{rsi:0.##} ({technical.RsiSignal})")
                )
            );
        }
        else
        {
            factors.Add(new AnalysisFactorDto("rsi14", "RSI (14)", "neutral", "insufficient_data"));
        }

        // 2. MACD (12, 26, 9)
        var (macdPts, macdImpact) = technical.MacdState switch
        {
            "bullish" => (25, "bullish"),
            "bearish" => (-25, "bearish"),
            _ => (0, "neutral"),
        };
        score += macdPts;
        factors.Add(new AnalysisFactorDto("macd", "MACD (12,26,9)", macdImpact, technical.MacdState));

        // 3. Trend Alignment (Price vs SMA7 & SMA25)
        if (technical.Sma7 is { } sma7 && technical.Sma25 is { } sma25)
        {
            var (maPts, maImpact, maText) =
                price > sma7 && sma7 > sma25 ? (25, "bullish", "Price > SMA7 > SMA25")
                : price < sma7 && sma7 < sma25 ? (-25, "bearish", "Price < SMA7 < SMA25")
                : price > sma25 ? (10, "bullish", "Price > SMA25")
                : price < sma25 ? (-10, "bearish", "Price < SMA25")
                : (0, "neutral", "Consolidating near MAs");
            score += maPts;
            factors.Add(new AnalysisFactorDto("ma_trend", "MA Alignment", maImpact, maText));
        }
        else if (technical.Sma7 is { } sma7Only)
        {
            var above = price >= sma7Only;
            score += above ? 10 : -10;
            factors.Add(
                new AnalysisFactorDto(
                    "ma_trend",
                    "MA Alignment",
                    above ? "bullish" : "bearish",
                    above ? "Price >= SMA7" : "Price < SMA7"
                )
            );
        }

        // 4. Bollinger %B
        if (technical.BollingerPercentB is { } percentB)
        {
            var (bbPts, bbImpact) = percentB switch
            {
                >= 0.5m and <= 0.85m => (10, "bullish"),
                > 0.85m => (-5, "neutral"),
                < 0.15m => (5, "neutral"),
                _ => (-5, "bearish"),
            };
            score += bbPts;
            factors.Add(
                new AnalysisFactorDto(
                    "bollinger_pct_b",
                    "Bollinger %B",
                    bbImpact,
                    string.Create(CultureInfo.InvariantCulture, $"{percentB:0.##}")
                )
            );
        }

        // 5. 24h Momentum
        if (change24hPct is { } chg)
        {
            var (momPts, momImpact) = chg switch
            {
                >= 5m => (15, "bullish"),
                >= 1m => (8, "bullish"),
                <= -5m => (-15, "bearish"),
                <= -1m => (-8, "bearish"),
                _ => (0, "neutral"),
            };
            score += momPts;
            factors.Add(
                new AnalysisFactorDto(
                    "momentum_24h",
                    "24h Momentum",
                    momImpact,
                    string.Create(CultureInfo.InvariantCulture, $"{chg:+0.##;-0.##;0}%")
                )
            );
        }

        // 6. Liquidity Tier
        var (liqPts, liqImpact) = fundamental.LiquidityTier switch
        {
            "high" => (10, "bullish"),
            "moderate" => (5, "bullish"),
            "low" => (-5, "bearish"),
            _ => (0, "neutral"),
        };
        score += liqPts;
        var liqText = fundamental.LiquidityRatioPct is { } ratio
            ? string.Create(CultureInfo.InvariantCulture, $"{ratio:0.##}% ({fundamental.LiquidityTier})")
            : fundamental.LiquidityTier;
        factors.Add(new AnalysisFactorDto("liquidity", "Liquidity (Vol/MCap)", liqImpact, liqText));

        var clamped = Math.Clamp(score, -100, 100);
        var trendSignal = clamped switch
        {
            >= 45 => "strong_bullish",
            >= 15 => "bullish",
            <= -45 => "strong_bearish",
            <= -15 => "bearish",
            _ => "neutral",
        };

        return (clamped, trendSignal, factors);
    }

    private static decimal?[] ComputeEmaSeries(IReadOnlyList<decimal> closes, int period)
    {
        var result = new decimal?[closes.Count];
        if (closes.Count < period)
        {
            return result;
        }

        decimal sum = 0m;
        for (var i = 0; i < period; i++)
        {
            sum += closes[i];
        }

        var ema = sum / period;
        result[period - 1] = ema;

        var k = 2m / (period + 1);
        for (var i = period; i < closes.Count; i++)
        {
            ema = (closes[i] * k) + (ema * (1m - k));
            result[i] = ema;
        }

        return result;
    }

    private static List<double> ComputeLogReturns(IReadOnlyList<decimal> closes)
    {
        var returns = new List<double>(Math.Max(0, closes.Count - 1));
        for (var i = 1; i < closes.Count; i++)
        {
            if (closes[i - 1] <= 0m || closes[i] <= 0m)
            {
                continue;
            }

            var r = Math.Log((double)(closes[i] / closes[i - 1]));
            if (double.IsFinite(r))
            {
                returns.Add(r);
            }
        }

        return returns;
    }

    private static (double Mean, double SampleStdDev) MeanAndSampleStdDev(IReadOnlyList<double> values)
    {
        var mean = values.Average();
        double sumSq = 0d;
        for (var i = 0; i < values.Count; i++)
        {
            var diff = values[i] - mean;
            sumSq += diff * diff;
        }

        var stdDev = Math.Sqrt(sumSq / (values.Count - 1));
        return (mean, stdDev);
    }

    private static double GetPeriodsPerYear(string interval) =>
        interval.Trim().ToLowerInvariant() switch
        {
            "15m" => 35040d,
            "1h" => 8760d,
            "4h" => 2190d,
            "1d" => 365d,
            _ => 8760d,
        };

    /// <summary>Maps a 0..100 sentiment index to a canonical market sentiment regime label.</summary>
    public static string GetSentimentRegime(int sentimentIndex) =>
        sentimentIndex switch
        {
            <= 20 => "extreme_fear",
            <= 40 => "fear",
            <= 60 => "neutral",
            <= 80 => "greed",
            _ => "extreme_greed",
        };

    /// <summary>
    /// Computes deterministic market sentiment index (0..100), regime, and 4 sub-scores from market breadth,
    /// BTC RSI(14)/24h change, BTC annualized volatility, and global turnover liquidity.
    /// </summary>
    public static (int SentimentIndex, string SentimentRegime, SentimentBreakdownDto Breakdown) ComputeMarketSentiment(
        int totalCoins,
        decimal advancersPct,
        decimal? btcRsi14,
        decimal? btcChange24hPct,
        decimal? marketWeightedChange24hPct,
        decimal? btcVolatilityPct,
        decimal totalMarketCapUsd,
        decimal totalVolume24hUsd
    )
    {
        var breadthScore = totalCoins > 0 ? ClampScore(advancersPct) : 50;

        int momentumScore;
        if (btcRsi14 is { } rsi)
        {
            momentumScore = ClampScore(rsi);
        }
        else if ((btcChange24hPct ?? marketWeightedChange24hPct) is { } change24h)
        {
            momentumScore = ClampScore(50m + (change24h * 5m));
        }
        else
        {
            momentumScore = 50;
        }

        var stabilityScore = btcVolatilityPct is { } vol ? ClampScore(100m - (vol * 100m / 150m)) : 50;

        var liquidityScore =
            totalMarketCapUsd > 0m ? ClampScore((totalVolume24hUsd / totalMarketCapUsd * 100m) * 10m) : 0;

        var weighted =
            (breadthScore * 0.30m) + (momentumScore * 0.35m) + (stabilityScore * 0.20m) + (liquidityScore * 0.15m);

        var sentimentIndex = ClampScore(weighted);
        var regime = GetSentimentRegime(sentimentIndex);
        var breakdown = new SentimentBreakdownDto(
            breadthScore,
            momentumScore,
            stabilityScore,
            liquidityScore,
            btcRsi14,
            btcVolatilityPct
        );

        return (sentimentIndex, regime, breakdown);
    }

    private static int ClampScore(decimal raw) =>
        Math.Clamp((int)Math.Round(raw, MidpointRounding.AwayFromZero), 0, 100);

    private static decimal? ScalePrice(decimal? value, decimal fxRate) => value is { } v ? v * fxRate : null;

    private static decimal? ToSafeDecimal(double value) =>
        double.IsFinite(value) && (decimal)Math.Abs(value) < MaxRepresentable ? (decimal)value : null;
}
