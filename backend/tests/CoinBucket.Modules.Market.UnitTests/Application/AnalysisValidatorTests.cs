using CoinBucket.Modules.Market.Application.Analysis;

namespace CoinBucket.Modules.Market.UnitTests.Application;

public class AnalysisValidatorTests
{
    private readonly GetCoinAnalysisValidator _coinAnalysisValidator = new();
    private readonly CompareCoinsValidator _compareValidator = new();
    private readonly AnalyzeWithAiValidator _aiValidator = new();
    private readonly GetMarketIntelligenceValidator _intelligenceValidator = new();
    private readonly ScreenCoinsValidator _screenerValidator = new();

    [Fact]
    public void GetCoinAnalysis_accepts_valid_inputs_and_rejects_invalid_interval()
    {
        _coinAnalysisValidator.Validate(new GetCoinAnalysisQuery("bitcoin", "1h", 120, "USD")).IsValid.ShouldBeTrue();
        _coinAnalysisValidator.Validate(new GetCoinAnalysisQuery("bitcoin", "5m", 120, "USD")).IsValid.ShouldBeFalse();
        _coinAnalysisValidator.Validate(new GetCoinAnalysisQuery("", "1h", 120, "USD")).IsValid.ShouldBeFalse();
        _coinAnalysisValidator.Validate(new GetCoinAnalysisQuery("bitcoin", "1h", 0, "USD")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void CompareCoins_requires_2_to_4_distinct_slugs()
    {
        _compareValidator
            .Validate(new CompareCoinsQuery(["bitcoin", "ethereum"], "1d", 60, "USD"))
            .IsValid.ShouldBeTrue();
        _compareValidator.Validate(new CompareCoinsQuery(["bitcoin"], "1d", 60, "USD")).IsValid.ShouldBeFalse();
        _compareValidator
            .Validate(new CompareCoinsQuery(["bitcoin", "bitcoin"], "1d", 60, "USD"))
            .IsValid.ShouldBeFalse();
        _compareValidator
            .Validate(new CompareCoinsQuery(["btc", "eth", "sol", "xrp", "ada"], "1d", 60, "USD"))
            .IsValid.ShouldBeFalse();
    }

    [Fact]
    public void AnalyzeWithAi_validates_messages_methodology_and_language()
    {
        var valid = new AnalyzeWithAiCommand(
            [new AiChatMessageDto("user", "Phân tích Bitcoin")],
            ["bitcoin"],
            "comprehensive",
            "vi",
            "1h"
        );
        _aiValidator.Validate(valid).IsValid.ShouldBeTrue();

        var emptyMessages = valid with { Messages = [] };
        _aiValidator.Validate(emptyMessages).IsValid.ShouldBeFalse();

        var noUserRole = valid with { Messages = [new AiChatMessageDto("assistant", "Hello")] };
        _aiValidator.Validate(noUserRole).IsValid.ShouldBeFalse();

        var badMethodology = valid with { Methodology = "astrology" };
        _aiValidator.Validate(badMethodology).IsValid.ShouldBeFalse();

        var badLanguage = valid with { Language = "fr" };
        _aiValidator.Validate(badLanguage).IsValid.ShouldBeFalse();

        var tooManyFocusSlugs = valid with { FocusSlugs = ["a", "b", "c", "d", "e"] };
        _aiValidator.Validate(tooManyFocusSlugs).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void GetMarketIntelligence_validates_currency_code()
    {
        _intelligenceValidator.Validate(new GetMarketIntelligenceQuery("USD")).IsValid.ShouldBeTrue();
        _intelligenceValidator.Validate(new GetMarketIntelligenceQuery("VND")).IsValid.ShouldBeTrue();
        _intelligenceValidator.Validate(new GetMarketIntelligenceQuery("")).IsValid.ShouldBeFalse();
        _intelligenceValidator.Validate(new GetMarketIntelligenceQuery("US")).IsValid.ShouldBeFalse();
        _intelligenceValidator.Validate(new GetMarketIntelligenceQuery("USDA")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void ScreenCoins_validates_currency_limit_and_filter_enums()
    {
        _screenerValidator.Validate(new ScreenCoinsQuery()).IsValid.ShouldBeTrue();
        _screenerValidator
            .Validate(
                new ScreenCoinsQuery(
                    RsiZone: "oversold",
                    MacdState: "bullish",
                    TrendSignal: "strong_bullish",
                    LiquidityTier: "high",
                    Category: "layer-1",
                    MinScore: 20,
                    Currency: "VND",
                    Limit: 50
                )
            )
            .IsValid.ShouldBeTrue();

        _screenerValidator.Validate(new ScreenCoinsQuery(Currency: "")).IsValid.ShouldBeFalse();
        _screenerValidator.Validate(new ScreenCoinsQuery(Currency: "US")).IsValid.ShouldBeFalse();
        _screenerValidator.Validate(new ScreenCoinsQuery(Currency: "USDA")).IsValid.ShouldBeFalse();

        _screenerValidator.Validate(new ScreenCoinsQuery(Limit: 0)).IsValid.ShouldBeFalse();
        _screenerValidator.Validate(new ScreenCoinsQuery(Limit: 51)).IsValid.ShouldBeFalse();
        _screenerValidator.Validate(new ScreenCoinsQuery(Limit: 1)).IsValid.ShouldBeTrue();

        _screenerValidator.Validate(new ScreenCoinsQuery(RsiZone: "neutral")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(RsiZone: "overbought")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(RsiZone: "extreme")).IsValid.ShouldBeFalse();

        _screenerValidator.Validate(new ScreenCoinsQuery(MacdState: "bearish")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(MacdState: "neutral")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(MacdState: "crossover")).IsValid.ShouldBeFalse();

        _screenerValidator.Validate(new ScreenCoinsQuery(TrendSignal: "strong_bearish")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(TrendSignal: "bearish")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(TrendSignal: "bullish")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(TrendSignal: "neutral")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(TrendSignal: "moon")).IsValid.ShouldBeFalse();

        _screenerValidator.Validate(new ScreenCoinsQuery(LiquidityTier: "moderate")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(LiquidityTier: "low")).IsValid.ShouldBeTrue();
        _screenerValidator.Validate(new ScreenCoinsQuery(LiquidityTier: "unknown")).IsValid.ShouldBeFalse();
    }
}
