namespace CoinBucket.Modules.Market.Application.Analysis;

public sealed record CoinAnalysisDto(
    string Slug,
    string Symbol,
    string Name,
    string Interval,
    int CandleCount,
    string Currency,
    decimal Price,
    decimal? Change24hPct,
    decimal? MarketCap,
    decimal? Volume24h,
    TechnicalIndicatorsDto Technical,
    QuantitativeMetricsDto Quantitative,
    FundamentalMetricsDto Fundamental,
    int CompositeScore,
    string TrendSignal,
    IReadOnlyList<AnalysisFactorDto> Factors,
    DateTimeOffset ComputedAt
)
{
    public IReadOnlyList<IndicatorSeriesPointDto> Series { get; init; } = [];
}

public sealed record IndicatorSeriesPointDto(
    long Time,
    decimal? Rsi14,
    decimal? MacdLine,
    decimal? MacdSignal,
    decimal? MacdHistogram
);

public sealed record TechnicalIndicatorsDto(
    decimal? Rsi14,
    string RsiSignal,
    decimal? Sma7,
    decimal? Sma25,
    decimal? Ema12,
    decimal? Ema26,
    decimal? MacdLine,
    decimal? MacdSignal,
    decimal? MacdHistogram,
    string MacdState,
    decimal? BollingerUpper,
    decimal? BollingerMiddle,
    decimal? BollingerLower,
    decimal? BollingerBandwidthPct,
    decimal? BollingerPercentB,
    decimal? SupportLevel,
    decimal? ResistanceLevel
);

public sealed record QuantitativeMetricsDto(
    decimal? PeriodReturnPct,
    decimal? AnnualizedVolatilityPct,
    decimal? MaxDrawdownPct,
    decimal? SharpeLikeRatio,
    decimal? Range24hPct
);

public sealed record FundamentalMetricsDto(
    int? Rank,
    decimal? LiquidityRatioPct,
    string LiquidityTier,
    decimal? CirculatingSupply,
    decimal? TotalSupply,
    decimal? MaxSupply,
    decimal? CirculatingSupplyPct,
    decimal? Fdv,
    decimal? FdvToMcapRatio,
    decimal? Ath,
    decimal? AthDrawdownPct
);

public sealed record AnalysisFactorDto(string Key, string Label, string Impact, string ValueText);

public sealed record CoinComparisonDto(
    string Interval,
    string Currency,
    IReadOnlyList<CoinAnalysisDto> Coins,
    IReadOnlyList<ComparisonSeriesDto> Series,
    IReadOnlyList<CorrelationPairDto> CorrelationMatrix,
    DateTimeOffset ComputedAt
);

public sealed record ComparisonSeriesDto(
    string Slug,
    string Symbol,
    string Name,
    IReadOnlyList<ComparisonPointDto> Points
);

public sealed record ComparisonPointDto(long Time, decimal Price, decimal PctReturn, decimal Base100);

public sealed record CorrelationPairDto(string SlugA, string SlugB, decimal? Correlation);

public sealed record AiModelOptionDto(string Id, string Label, string Provider, bool IsDefault, bool IsFree);

public sealed record AiChatMessageDto(string Role, string Content);

public sealed record AiAnalysisChatResponseDto(
    string Reply,
    string ModelUsed,
    bool UsedFallback,
    string Methodology,
    IReadOnlyList<CoinAnalysisDto> AnalyzedCoins,
    IReadOnlyList<CorrelationPairDto> CorrelationMatrix,
    IReadOnlyList<string> SuggestedPrompts,
    DateTimeOffset GeneratedAt
);

public sealed record MarketIntelligenceDto(
    int SentimentIndex,
    string SentimentRegime,
    SentimentBreakdownDto Breakdown,
    MarketBreadthDto Breadth,
    IReadOnlyList<LiquidityLeaderDto> LiquidityLeaders,
    IReadOnlyList<SectorPerformanceDto> Sectors,
    DateTimeOffset ComputedAt,
    string Currency = "USD"
)
{
    public MarketIntelligenceDto ConvertTo(decimal ratePerUsd, string currency) =>
        this with
        {
            LiquidityLeaders = [.. LiquidityLeaders.Select(l => l.ConvertTo(ratePerUsd))],
            Sectors = [.. Sectors.Select(s => s.ConvertTo(ratePerUsd))],
            Currency = currency,
        };
}

public sealed record SentimentBreakdownDto(
    int BreadthScore,
    int MomentumScore,
    int StabilityScore,
    int LiquidityScore,
    decimal? BtcRsi14,
    decimal? BtcVolatilityPct
);

public sealed record MarketBreadthDto(
    int TotalCoins,
    int Advancers,
    int Decliners,
    int Unchanged,
    decimal AdvancersPct,
    decimal? WeightedChange24hPct
);

public sealed record LiquidityLeaderDto(
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    decimal Price,
    decimal? Change24hPct,
    decimal MarketCap,
    decimal Volume24h,
    decimal LiquidityRatioPct
)
{
    public LiquidityLeaderDto ConvertTo(decimal ratePerUsd) =>
        this with
        {
            Price = Price * ratePerUsd,
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
        };
}

public sealed record SectorPerformanceDto(
    string Id,
    string Name,
    int CoinCount,
    decimal MarketCap,
    decimal Volume24h,
    decimal? WeightedChange24hPct
)
{
    public SectorPerformanceDto ConvertTo(decimal ratePerUsd) =>
        this with
        {
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
        };
}

public sealed record ScreenerResponseDto(
    int TotalScanned,
    int MatchedCount,
    IReadOnlyList<ScreenerCoinDto> Items,
    DateTimeOffset ComputedAt,
    string Currency = "USD"
);

public sealed record ScreenerCoinDto(
    string Slug,
    string Symbol,
    string Name,
    string? ImageUrl,
    int? Rank,
    decimal Price,
    decimal? Change24hPct,
    decimal? MarketCap,
    decimal? Volume24h,
    decimal? Rsi14,
    string RsiSignal,
    string MacdState,
    decimal? AnnualizedVolatilityPct,
    decimal? LiquidityRatioPct,
    string LiquidityTier,
    decimal? AthDrawdownPct,
    int CompositeScore,
    string TrendSignal,
    IReadOnlyList<string> Categories
)
{
    public ScreenerCoinDto ConvertTo(decimal ratePerUsd) =>
        this with
        {
            Price = Price * ratePerUsd,
            MarketCap = MarketCap * ratePerUsd,
            Volume24h = Volume24h * ratePerUsd,
        };
}
