using System.Text.Json;
using CoinBucket.BuildingBlocks.Application.Abstractions;
using CoinBucket.BuildingBlocks.Application.Messaging;
using CoinBucket.Modules.Market.Application.Analysis;
using CoinBucket.Modules.Market.Application.Categories;
using CoinBucket.Modules.Market.Application.Coins;
using CoinBucket.Modules.Market.Application.Global;
using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.Application.Agent.Tools;

internal static class ToolText
{
    public static string L(string language, string vi, string en) => language == "vi" ? vi : en;

    public static string Interval(AgentArgs args, AgentToolContext context, string fallback = "1h")
    {
        var raw = args.String("interval");
        if (CandleInterval.TryParse(raw, out var parsed))
        {
            return parsed.Code;
        }

        return CandleInterval.TryParse(context.DefaultInterval, out var preferred) ? preferred.Code : fallback;
    }

    public static string CoinLabel(AgentArgs args, string name = "coin") =>
        (args.String(name) ?? "?").ToUpperInvariant();

    public static AgentCoinCard Card(CoinSummaryDto c) =>
        new(c.Slug, c.Symbol, c.Name, c.ImageUrl, AgentJson.Price(c.Price), AgentJson.Round(c.Change24hPct), c.Rank);

    public static object Summary(CoinSummaryDto c) =>
        new
        {
            c.Slug,
            c.Symbol,
            c.Name,
            c.Rank,
            priceUsd = AgentJson.Price(c.Price),
            change24hPct = AgentJson.Round(c.Change24hPct),
            marketCapUsd = AgentJson.Whole(c.MarketCap),
            volume24hUsd = AgentJson.Whole(c.Volume24h),
        };

    public const string CoinParam =
        """{"type":"string","description":"Coin slug, ticker or name, e.g. \"bitcoin\", \"BTC\" or \"Solana\"."}""";

    public const string IntervalParam =
        """{"type":"string","enum":["15m","1h","4h","1d"],"description":"Candle interval. 1h/4h for short-term, 1d for multi-week trends."}""";
}

/// <summary>Looks up coins by name/ticker; the agent's entry point for resolving what the user means.</summary>
internal sealed class SearchCoinsTool(IQueryHandler<GetCoinsQuery, PagedResult<CoinSummaryDto>> coins) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "query":{"type":"string","description":"Name, ticker or partial name to search for."},
          "limit":{"type":"integer","minimum":1,"maximum":10,"description":"Max results (default 5)."}
        },"required":["query"]}
        """
    );

    public string Name => "search_coins";

    public string Description =>
        "Search listed coins by name or ticker. Use when unsure which coin the user means or to find a coin's slug.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, $"Tìm coin \"{args.String("query")}\"", $"Searching coins \"{args.String("query")}\"");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var query = args.String("query");
        if (query is null)
        {
            return AgentToolResult.Fail("Argument 'query' is required.");
        }

        var limit = Math.Clamp(args.Int("limit") ?? 5, 1, 10);
        var result = await coins.Handle(
            new GetCoinsQuery(1, limit, CoinSort.Rank, query[..Math.Min(query.Length, 64)]),
            cancellationToken
        );
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var items = result.Value.Items;
        return AgentToolResult.Success(
            new { results = items.Select(ToolText.Summary) },
            ToolText.L(context.Language, $"Tìm thấy {items.Count} coin", $"Found {items.Count} coin(s)"),
            [.. items.Select(ToolText.Card)]
        );
    }
}

/// <summary>Profile of one coin: price, 24h range, supply, ATH and sectors.</summary>
internal sealed class GetCoinOverviewTool(
    CoinResolver resolver,
    IQueryHandler<GetCoinBySlugQuery, CoinDetailDto> details
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        $$"""{"type":"object","properties":{"coin":{{ToolText.CoinParam}}},"required":["coin"]}"""
    );

    public string Name => "get_coin_overview";

    public string Description =>
        "Live profile of one coin: price, 24h change/high/low, market cap, volume, rank, supply (circulating/total/max), all-time high and categories.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(
            language,
            $"Lấy thông tin {ToolText.CoinLabel(args)}",
            $"Fetching {ToolText.CoinLabel(args)} profile"
        );

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var coin = await resolver.ResolveAsync(args.String("coin"), cancellationToken);
        if (coin is null)
        {
            return AgentToolResult.Fail($"Coin '{args.String("coin")}' is not listed on CoinBucket. Try search_coins.");
        }

        var result = await details.Handle(new GetCoinBySlugQuery(coin.Slug), cancellationToken);
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var d = result.Value;
        return AgentToolResult.Success(
            new
            {
                d.Slug,
                d.Symbol,
                d.Name,
                d.Rank,
                priceUsd = AgentJson.Price(d.Price),
                change24hPct = AgentJson.Round(d.Change24hPct),
                high24hUsd = AgentJson.Price(d.High24h),
                low24hUsd = AgentJson.Price(d.Low24h),
                marketCapUsd = AgentJson.Whole(d.MarketCap),
                volume24hUsd = AgentJson.Whole(d.Volume24h),
                circulatingSupply = AgentJson.Whole(d.CirculatingSupply),
                totalSupply = AgentJson.Whole(d.TotalSupply),
                maxSupply = AgentJson.Whole(d.MaxSupply),
                athUsd = AgentJson.Price(d.Ath),
                athDate = d.AthDate?.ToString("yyyy-MM-dd"),
                pctFromAth = d.Ath is > 0m ? AgentJson.Round((d.Price - d.Ath.Value) / d.Ath.Value * 100m) : null,
                categories = d.Categories.Select(c => c.Name),
                lastUpdatedAt = d.LastUpdatedAt,
            },
            $"{d.Name} ({d.Symbol}) ${AgentJson.Price(d.Price)}",
            [coin.ToCard()],
            new AgentLink($"{d.Name} ({d.Symbol})", $"/coins/{d.Slug}")
        );
    }
}

/// <summary>Full quantitative read of one coin (technical + risk + tokenomics + composite score).</summary>
internal sealed class AnalyzeCoinTool(
    CoinResolver resolver,
    IQueryHandler<GetCoinAnalysisQuery, CoinAnalysisDto> analysis
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        $$"""{"type":"object","properties":{"coin":{{ToolText.CoinParam}},"interval":{{ToolText.IntervalParam}}},"required":["coin"]}"""
    );

    public string Name => "analyze_coin";

    public string Description =>
        "Technical & quantitative analysis of one coin computed from live candles: RSI-14, MACD, SMA/EMA, Bollinger Bands, support/resistance, volatility, max drawdown, Sharpe-like ratio, liquidity, FDV/MCap, ATH drawdown, composite score (-100..100) and trend signal. Use for any trend, signal, entry/exit-level or risk question.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(
            language,
            $"Phân tích kỹ thuật {ToolText.CoinLabel(args)} ({args.String("interval") ?? "1h"})",
            $"Analyzing {ToolText.CoinLabel(args)} ({args.String("interval") ?? "1h"})"
        );

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var coin = await resolver.ResolveAsync(args.String("coin"), cancellationToken);
        if (coin is null)
        {
            return AgentToolResult.Fail($"Coin '{args.String("coin")}' is not listed on CoinBucket. Try search_coins.");
        }

        var interval = ToolText.Interval(args, context);
        var result = await analysis.Handle(new GetCoinAnalysisQuery(coin.Slug, interval, 120), cancellationToken);
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var a = result.Value;
        return AgentToolResult.Success(
            Project(a),
            ToolText.L(
                context.Language,
                $"{a.Symbol}: điểm {a.CompositeScore}, {a.TrendSignal}",
                $"{a.Symbol}: score {a.CompositeScore}, {a.TrendSignal}"
            ),
            [coin.ToCard(a.TrendSignal, a.CompositeScore)],
            new AgentLink($"{a.Name} ({a.Symbol})", $"/coins/{a.Slug}")
        );
    }

    internal static object Project(CoinAnalysisDto a) =>
        new
        {
            a.Slug,
            a.Symbol,
            a.Name,
            a.Interval,
            a.CandleCount,
            priceUsd = AgentJson.Price(a.Price),
            change24hPct = AgentJson.Round(a.Change24hPct),
            marketCapUsd = AgentJson.Whole(a.MarketCap),
            volume24hUsd = AgentJson.Whole(a.Volume24h),
            a.CompositeScore,
            a.TrendSignal,
            technical = new
            {
                rsi14 = AgentJson.Round(a.Technical.Rsi14),
                a.Technical.RsiSignal,
                a.Technical.MacdState,
                macdLine = AgentJson.Price(a.Technical.MacdLine),
                macdSignal = AgentJson.Price(a.Technical.MacdSignal),
                macdHistogram = AgentJson.Price(a.Technical.MacdHistogram),
                sma7 = AgentJson.Price(a.Technical.Sma7),
                sma25 = AgentJson.Price(a.Technical.Sma25),
                ema12 = AgentJson.Price(a.Technical.Ema12),
                ema26 = AgentJson.Price(a.Technical.Ema26),
                bollingerUpper = AgentJson.Price(a.Technical.BollingerUpper),
                bollingerMiddle = AgentJson.Price(a.Technical.BollingerMiddle),
                bollingerLower = AgentJson.Price(a.Technical.BollingerLower),
                bollingerBandwidthPct = AgentJson.Round(a.Technical.BollingerBandwidthPct),
                bollingerPercentB = AgentJson.Round(a.Technical.BollingerPercentB),
                support = AgentJson.Price(a.Technical.SupportLevel),
                resistance = AgentJson.Price(a.Technical.ResistanceLevel),
            },
            risk = new
            {
                periodReturnPct = AgentJson.Round(a.Quantitative.PeriodReturnPct),
                annualizedVolatilityPct = AgentJson.Round(a.Quantitative.AnnualizedVolatilityPct),
                maxDrawdownPct = AgentJson.Round(a.Quantitative.MaxDrawdownPct),
                sharpeLike = AgentJson.Round(a.Quantitative.SharpeLikeRatio),
                range24hPct = AgentJson.Round(a.Quantitative.Range24hPct),
            },
            fundamental = new
            {
                a.Fundamental.Rank,
                liquidityRatioPct = AgentJson.Round(a.Fundamental.LiquidityRatioPct),
                a.Fundamental.LiquidityTier,
                circulatingSupplyPct = AgentJson.Round(a.Fundamental.CirculatingSupplyPct),
                fdvUsd = AgentJson.Whole(a.Fundamental.Fdv),
                fdvToMcap = AgentJson.Round(a.Fundamental.FdvToMcapRatio),
                athUsd = AgentJson.Price(a.Fundamental.Ath),
                athDrawdownPct = AgentJson.Round(a.Fundamental.AthDrawdownPct),
            },
            factors = a.Factors.Select(f => new
            {
                f.Label,
                f.Impact,
                value = f.ValueText,
            }),
        };
}

/// <summary>Side-by-side analysis of 2–4 coins with a return-correlation matrix.</summary>
internal sealed class CompareCoinsTool(
    CoinResolver resolver,
    IQueryHandler<CompareCoinsQuery, CoinComparisonDto> compare
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        $$"""
        {"type":"object","properties":{
          "coins":{"type":"array","items":{"type":"string"},"minItems":2,"maxItems":4,"description":"2-4 coin slugs, tickers or names."},
          "interval":{{ToolText.IntervalParam}}
        },"required":["coins"]}
        """
    );

    public string Name => "compare_coins";

    public string Description =>
        "Compare 2-4 coins side by side: price, period return, volatility, max drawdown, Sharpe-like ratio, RSI, MACD, liquidity, FDV/MCap, composite score, plus pairwise return correlation.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language)
    {
        var list = string.Join(" · ", args.StringList("coins").Select(c => c.ToUpperInvariant()));
        return ToolText.L(language, $"So sánh {list}", $"Comparing {list}");
    }

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var resolved = new List<ResolvedCoin>();
        foreach (var raw in args.StringList("coins").Take(4))
        {
            var coin = await resolver.ResolveAsync(raw, cancellationToken);
            if (coin is null)
            {
                return AgentToolResult.Fail($"Coin '{raw}' is not listed on CoinBucket. Try search_coins.");
            }

            if (resolved.All(r => r.Slug != coin.Slug))
            {
                resolved.Add(coin);
            }
        }

        if (resolved.Count < 2)
        {
            return AgentToolResult.Fail("Provide at least 2 different coins to compare.");
        }

        var interval = ToolText.Interval(args, context, "1d");
        var result = await compare.Handle(
            new CompareCoinsQuery([.. resolved.Select(r => r.Slug)], interval, 90),
            cancellationToken
        );
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var dto = result.Value;
        var slugs = string.Join(',', resolved.Select(r => r.Slug));
        return AgentToolResult.Success(
            new
            {
                dto.Interval,
                coins = dto.Coins.Select(AnalyzeCoinTool.Project),
                correlation = dto
                    .CorrelationMatrix.Where(p => string.CompareOrdinal(p.SlugA, p.SlugB) < 0)
                    .Select(p => new
                    {
                        a = p.SlugA,
                        b = p.SlugB,
                        r = AgentJson.Round(p.Correlation, 3),
                    }),
            },
            string.Join(" · ", dto.Coins.Select(c => $"{c.Symbol} {c.CompositeScore}")),
            [.. dto.Coins.Select(c => resolved.First(r => r.Slug == c.Slug).ToCard(c.TrendSignal, c.CompositeScore))],
            new AgentLink(ToolText.L(context.Language, "Mở bảng so sánh", "Open comparison"), $"/compare?coins={slugs}")
        );
    }
}

/// <summary>Down-sampled close series and range statistics for one coin.</summary>
internal sealed class GetPriceHistoryTool(
    CoinResolver resolver,
    IQueryHandler<GetCandlesQuery, IReadOnlyList<Candle>> candles
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        $$"""
        {"type":"object","properties":{
          "coin":{{ToolText.CoinParam}},
          "interval":{{ToolText.IntervalParam}},
          "periods":{"type":"integer","minimum":5,"maximum":365,"description":"How many candles back to look (default 30). E.g. 7 with 1d = last week, 24 with 1h = last day."}
        },"required":["coin"]}
        """
    );

    public string Name => "get_price_history";

    public string Description =>
        "Historical price performance of a coin over a window: start/end price, % change, period high/low (with dates) and a down-sampled close series. Use for 'how did X do this week/month' questions.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(
            language,
            $"Lấy lịch sử giá {ToolText.CoinLabel(args)}",
            $"Loading {ToolText.CoinLabel(args)} price history"
        );

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var coin = await resolver.ResolveAsync(args.String("coin"), cancellationToken);
        if (coin is null)
        {
            return AgentToolResult.Fail($"Coin '{args.String("coin")}' is not listed on CoinBucket. Try search_coins.");
        }

        var interval = ToolText.Interval(args, context, "1d");
        var periods = Math.Clamp(args.Int("periods") ?? 30, 5, 365);
        var result = await candles.Handle(new GetCandlesQuery(coin.Slug, interval, periods), cancellationToken);
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var series = result.Value.OrderBy(c => c.Time).ToList();
        if (series.Count == 0)
        {
            return AgentToolResult.Fail($"No {interval} candle history is stored for {coin.Symbol} yet.");
        }

        var first = series[0];
        var last = series[^1];
        var high = series.MaxBy(c => c.High)!;
        var low = series.MinBy(c => c.Low)!;
        var step = Math.Max(1, (int)Math.Ceiling(series.Count / 40d));
        var sampled = series.Where((_, i) => i % step == 0 || i == series.Count - 1).ToList();

        static string Stamp(long unix, string iv) =>
            DateTimeOffset.FromUnixTimeSeconds(unix).ToString(iv == "1d" ? "yyyy-MM-dd" : "yyyy-MM-dd HH:mm");

        var changePct = first.Open > 0m ? (last.Close - first.Open) / first.Open * 100m : (decimal?)null;
        return AgentToolResult.Success(
            new
            {
                coin.Slug,
                coin.Symbol,
                interval,
                candles = series.Count,
                from = Stamp(first.Time, interval),
                to = Stamp(last.Time, interval),
                startPriceUsd = AgentJson.Price(first.Open),
                endPriceUsd = AgentJson.Price(last.Close),
                changePct = AgentJson.Round(changePct),
                highUsd = AgentJson.Price(high.High),
                highAt = Stamp(high.Time, interval),
                lowUsd = AgentJson.Price(low.Low),
                lowAt = Stamp(low.Time, interval),
                closes = sampled.Select(c => new { t = Stamp(c.Time, interval), c = AgentJson.Price(c.Close) }),
            },
            ToolText.L(
                context.Language,
                $"{coin.Symbol}: {AgentJson.Round(changePct)}% qua {series.Count} nến {interval}",
                $"{coin.Symbol}: {AgentJson.Round(changePct)}% over {series.Count}×{interval}"
            ),
            [coin.ToCard()]
        );
    }
}

/// <summary>Global market snapshot plus today's top movers and most viewed coins.</summary>
internal sealed class GetMarketOverviewTool(
    IQueryHandler<GetGlobalStatsQuery, GlobalStatsDto> global,
    IQueryHandler<GetHighlightsQuery, HighlightsDto> highlights
) : IAgentTool
{
    public string Name => "get_market_overview";

    public string Description =>
        "Whole-market snapshot: total market cap, 24h volume, BTC dominance, number of coins, top 24h gainers, top losers and trending (most viewed) coins.";

    public JsonElement Parameters => AgentJson.EmptySchema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, "Tổng quan thị trường", "Reading market overview");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var stats = await global.Handle(new GetGlobalStatsQuery(), cancellationToken);
        if (stats.IsFailure)
        {
            return AgentToolResult.FromError(stats.Error);
        }

        var movers = await highlights.Handle(new GetHighlightsQuery(), cancellationToken);
        var h = movers.IsSuccess ? movers.Value : null;

        static object Mover(HighlightCoinDto c) =>
            new
            {
                c.Slug,
                c.Symbol,
                priceUsd = AgentJson.Price(c.Price),
                change24hPct = AgentJson.Round(c.Change24hPct),
                volume24hUsd = AgentJson.Whole(c.Volume24h),
            };

        static AgentCoinCard Card(HighlightCoinDto c) =>
            new(
                c.Slug,
                c.Symbol,
                c.Name,
                c.ImageUrl,
                AgentJson.Price(c.Price),
                AgentJson.Round(c.Change24hPct),
                c.Rank
            );

        var s = stats.Value;
        return AgentToolResult.Success(
            new
            {
                totalMarketCapUsd = AgentJson.Whole(s.TotalMarketCap),
                totalVolume24hUsd = AgentJson.Whole(s.TotalVolume24h),
                btcDominancePct = AgentJson.Round(s.BtcDominancePct),
                s.ActiveCoins,
                s.UpdatedAt,
                topGainers = h?.TopGainers.Take(5).Select(Mover),
                topLosers = h?.TopLosers.Take(5).Select(Mover),
                trending = h?.Trending.Take(5).Select(Mover),
            },
            ToolText.L(
                context.Language,
                $"Vốn hóa ${AgentJson.Whole(s.TotalMarketCap):N0}, BTC.D {AgentJson.Round(s.BtcDominancePct)}%",
                $"Market cap ${AgentJson.Whole(s.TotalMarketCap):N0}, BTC.D {AgentJson.Round(s.BtcDominancePct)}%"
            ),
            h is null ? null : [.. h.TopGainers.Take(3).Select(Card), .. h.TopLosers.Take(2).Select(Card)]
        );
    }
}

/// <summary>Sentiment index, breadth, sector rotation and liquidity leaders.</summary>
internal sealed class GetMarketSentimentTool(
    IQueryHandler<GetMarketIntelligenceQuery, MarketIntelligenceDto> intelligence
) : IAgentTool
{
    public string Name => "get_market_sentiment";

    public string Description =>
        "Market regime & sentiment: sentiment index (0-100) with breadth/momentum/stability/liquidity sub-scores, advancers vs decliners, best and worst sectors by 24h change, and liquidity leaders. Use for 'how is the market', narratives and sector-rotation questions.";

    public JsonElement Parameters => AgentJson.EmptySchema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(language, "Đo tâm lý & dòng tiền thị trường", "Measuring market sentiment");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var result = await intelligence.Handle(new GetMarketIntelligenceQuery(), cancellationToken);
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var m = result.Value;
        var sectors = m.Sectors.Where(s => s.WeightedChange24hPct is not null).ToList();
        object Sector(SectorPerformanceDto s) =>
            new
            {
                s.Id,
                s.Name,
                s.CoinCount,
                marketCapUsd = AgentJson.Whole(s.MarketCap),
                change24hPct = AgentJson.Round(s.WeightedChange24hPct),
            };

        return AgentToolResult.Success(
            new
            {
                m.SentimentIndex,
                m.SentimentRegime,
                breakdown = new
                {
                    m.Breakdown.BreadthScore,
                    m.Breakdown.MomentumScore,
                    m.Breakdown.StabilityScore,
                    m.Breakdown.LiquidityScore,
                    btcRsi14 = AgentJson.Round(m.Breakdown.BtcRsi14),
                    btcVolatilityPct = AgentJson.Round(m.Breakdown.BtcVolatilityPct),
                },
                breadth = new
                {
                    m.Breadth.TotalCoins,
                    m.Breadth.Advancers,
                    m.Breadth.Decliners,
                    advancersPct = AgentJson.Round(m.Breadth.AdvancersPct),
                    weightedChange24hPct = AgentJson.Round(m.Breadth.WeightedChange24hPct),
                },
                bestSectors = sectors.OrderByDescending(s => s.WeightedChange24hPct).Take(5).Select(Sector),
                worstSectors = sectors.OrderBy(s => s.WeightedChange24hPct).Take(3).Select(Sector),
                liquidityLeaders = m
                    .LiquidityLeaders.Take(5)
                    .Select(l => new
                    {
                        l.Slug,
                        l.Symbol,
                        change24hPct = AgentJson.Round(l.Change24hPct),
                        liquidityRatioPct = AgentJson.Round(l.LiquidityRatioPct),
                    }),
            },
            ToolText.L(
                context.Language,
                $"Tâm lý {m.SentimentIndex}/100 ({m.SentimentRegime})",
                $"Sentiment {m.SentimentIndex}/100 ({m.SentimentRegime})"
            ),
            null,
            new AgentLink(ToolText.L(context.Language, "Mở Insights", "Open Insights"), "/insights")
        );
    }
}

/// <summary>Filters the market by technical state (RSI zone, MACD, trend, liquidity, sector, min score).</summary>
internal sealed class ScreenCoinsTool(IQueryHandler<ScreenCoinsQuery, ScreenerResponseDto> screener) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "rsiZone":{"type":"string","enum":["oversold","neutral","overbought"]},
          "macdState":{"type":"string","enum":["bullish","bearish","neutral"]},
          "trendSignal":{"type":"string","enum":["strong_bullish","bullish","neutral","bearish","strong_bearish"]},
          "liquidityTier":{"type":"string","enum":["high","moderate","low"]},
          "category":{"type":"string","description":"Category id from list_categories, e.g. \"layer-1\"."},
          "minScore":{"type":"integer","minimum":-100,"maximum":100,"description":"Minimum composite score."},
          "limit":{"type":"integer","minimum":1,"maximum":20,"description":"Max results (default 10)."}
        }}
        """
    );

    public string Name => "screen_coins";

    public string Description =>
        "Scan the market for coins matching technical filters (oversold/overbought RSI, bullish/bearish MACD, trend signal, liquidity tier, category, minimum composite score). Use to find opportunities or risks across many coins.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language)
    {
        var filters = string.Join(
            ", ",
            new[]
            {
                args.String("rsiZone"),
                args.String("macdState"),
                args.String("trendSignal"),
                args.String("category"),
            }.Where(f => f is not null)
        );
        return ToolText.L(language, $"Lọc thị trường ({filters})", $"Screening market ({filters})");
    }

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        static string? Norm(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim().ToLowerInvariant();

        var result = await screener.Handle(
            new ScreenCoinsQuery(
                Norm(args.String("rsiZone")),
                Norm(args.String("macdState")),
                Norm(args.String("trendSignal")),
                Norm(args.String("liquidityTier")),
                Norm(args.String("category")),
                args.Int("minScore"),
                "USD",
                Math.Clamp(args.Int("limit") ?? 10, 1, 20)
            ),
            cancellationToken
        );
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var r = result.Value;
        return AgentToolResult.Success(
            new
            {
                r.TotalScanned,
                r.MatchedCount,
                hint = r.MatchedCount == 0
                    ? "No coin matches every filter. Loosen at most one filter once (e.g. drop macdState), or tell the user nothing matches right now."
                    : null,
                items = r.Items.Select(i => new
                {
                    i.Slug,
                    i.Symbol,
                    i.Rank,
                    priceUsd = AgentJson.Price(i.Price),
                    change24hPct = AgentJson.Round(i.Change24hPct),
                    rsi14 = AgentJson.Round(i.Rsi14),
                    i.MacdState,
                    i.TrendSignal,
                    i.CompositeScore,
                    i.LiquidityTier,
                    athDrawdownPct = AgentJson.Round(i.AthDrawdownPct),
                }),
            },
            ToolText.L(
                context.Language,
                $"{r.MatchedCount}/{r.TotalScanned} coin khớp bộ lọc",
                $"{r.MatchedCount} of {r.TotalScanned} coins matched"
            ),
            [
                .. r
                    .Items.Take(6)
                    .Select(i => new AgentCoinCard(
                        i.Slug,
                        i.Symbol,
                        i.Name,
                        i.ImageUrl,
                        AgentJson.Price(i.Price),
                        AgentJson.Round(i.Change24hPct),
                        i.Rank,
                        i.TrendSignal,
                        i.CompositeScore
                    )),
            ],
            new AgentLink(ToolText.L(context.Language, "Mở bộ lọc", "Open screener"), "/screener")
        );
    }
}

/// <summary>Ranked coin lists: top by market cap, biggest gainers/losers, highest volume, optionally in one sector.</summary>
internal sealed class ListCoinsTool(IQueryHandler<GetCoinsQuery, PagedResult<CoinSummaryDto>> coins) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "sort":{"type":"string","enum":["rank","change_desc","change_asc","volume_desc","price_desc","price_asc"],"description":"rank = by market cap; change_desc = top gainers 24h; change_asc = top losers 24h."},
          "category":{"type":"string","description":"Optional category id from list_categories."},
          "limit":{"type":"integer","minimum":1,"maximum":25,"description":"Default 10."}
        }}
        """
    );

    public string Name => "list_coins";

    public string Description =>
        "Ranked list of coins: top N by market cap, top 24h gainers/losers, highest volume, optionally within a category.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        ToolText.L(
            language,
            $"Xếp hạng coin ({args.String("sort") ?? "rank"})",
            $"Ranking coins ({args.String("sort") ?? "rank"})"
        );

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var sort = args.String("sort")?.ToLowerInvariant();
        if (sort is null || !CoinSort.All.Contains(sort))
        {
            sort = CoinSort.Rank;
        }

        var result = await coins.Handle(
            new GetCoinsQuery(
                1,
                Math.Clamp(args.Int("limit") ?? 10, 1, 25),
                sort,
                null,
                args.String("category")?.ToLowerInvariant()
            ),
            cancellationToken
        );
        if (result.IsFailure)
        {
            return AgentToolResult.FromError(result.Error);
        }

        var items = result.Value.Items;
        return AgentToolResult.Success(
            new { sort, items = items.Select(ToolText.Summary) },
            ToolText.L(context.Language, $"{items.Count} coin", $"{items.Count} coins"),
            [.. items.Take(6).Select(ToolText.Card)]
        );
    }
}

/// <summary>Sector list with aggregate stats, or the members of one sector.</summary>
internal sealed class GetCategoriesTool(
    IQueryHandler<GetCategoriesQuery, IReadOnlyList<CategorySummaryDto>> categories,
    IQueryHandler<GetCategoryQuery, CategoryDetailDto> category
) : IAgentTool
{
    private static readonly JsonElement Schema = AgentJson.Schema(
        """
        {"type":"object","properties":{
          "category":{"type":"string","description":"Optional: category id or name to list its top coins. Omit to list categories."},
          "sort":{"type":"string","enum":["market_cap","change_desc","change_asc"],"description":"How to order the category list (default market_cap)."},
          "limit":{"type":"integer","minimum":1,"maximum":30,"description":"Default 12."}
        }}
        """
    );

    public string Name => "get_categories";

    public string Description =>
        "Crypto sectors/narratives (Layer 1, DeFi, AI, Meme, ...). Without 'category': list sectors with market cap, volume and 24h change. With 'category': that sector's top coins.";

    public JsonElement Parameters => Schema;

    public bool RequiresUser => false;

    public string Describe(AgentArgs args, string language) =>
        args.String("category") is { } c
            ? ToolText.L(language, $"Xem nhóm ngành {c}", $"Opening sector {c}")
            : ToolText.L(language, "Xếp hạng nhóm ngành", "Ranking sectors");

    public async Task<AgentToolResult> ExecuteAsync(
        AgentArgs args,
        AgentToolContext context,
        CancellationToken cancellationToken
    )
    {
        var limit = Math.Clamp(args.Int("limit") ?? 12, 1, 30);
        var all = await categories.Handle(new GetCategoriesQuery(), cancellationToken);
        if (all.IsFailure)
        {
            return AgentToolResult.FromError(all.Error);
        }

        if (args.String("category") is { } wanted)
        {
            var key = wanted.Trim().ToLowerInvariant();
            var match =
                all.Value.FirstOrDefault(c => c.Id.Equals(key, StringComparison.OrdinalIgnoreCase))
                ?? all.Value.FirstOrDefault(c => c.Name.Equals(wanted, StringComparison.OrdinalIgnoreCase))
                ?? all.Value.FirstOrDefault(c => c.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                return AgentToolResult.Fail(
                    $"Category '{wanted}' was not found. Call get_categories without arguments to list ids."
                );
            }

            var detail = await category.Handle(new GetCategoryQuery(match.Id), cancellationToken);
            if (detail.IsFailure)
            {
                return AgentToolResult.FromError(detail.Error);
            }

            var d = detail.Value;
            return AgentToolResult.Success(
                new
                {
                    d.Id,
                    d.Name,
                    d.CoinCount,
                    marketCapUsd = AgentJson.Whole(d.MarketCap),
                    volume24hUsd = AgentJson.Whole(d.Volume24h),
                    change24hPct = AgentJson.Round(d.Change24hPct),
                    topCoins = d.Coins.Take(limit).Select(ToolText.Summary),
                },
                $"{d.Name}: {d.CoinCount} coins, {AgentJson.Round(d.Change24hPct)}% 24h",
                [.. d.Coins.Take(6).Select(ToolText.Card)]
            );
        }

        IEnumerable<CategorySummaryDto> ordered = args.String("sort") switch
        {
            "change_desc" => all.Value.OrderByDescending(c => c.Change24hPct ?? decimal.MinValue),
            "change_asc" => all.Value.OrderBy(c => c.Change24hPct ?? decimal.MaxValue),
            _ => all.Value.OrderByDescending(c => c.MarketCap),
        };

        var list = ordered.Take(limit).ToList();
        return AgentToolResult.Success(
            new
            {
                categories = list.Select(c => new
                {
                    c.Id,
                    c.Name,
                    c.CoinCount,
                    marketCapUsd = AgentJson.Whole(c.MarketCap),
                    volume24hUsd = AgentJson.Whole(c.Volume24h),
                    change24hPct = AgentJson.Round(c.Change24hPct),
                }),
            },
            ToolText.L(context.Language, $"{list.Count} nhóm ngành", $"{list.Count} sectors")
        );
    }
}
