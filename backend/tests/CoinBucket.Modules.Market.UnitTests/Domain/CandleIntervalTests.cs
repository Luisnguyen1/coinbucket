using CoinBucket.Modules.Market.Domain.Coins;

namespace CoinBucket.Modules.Market.UnitTests.Domain;

public class CandleIntervalTests
{
    [Theory]
    [InlineData("15m", 15)]
    [InlineData("1h", 60)]
    [InlineData("4H", 240)]
    [InlineData(" 1d ", 1440)]
    public void TryParse_accepts_supported_codes(string code, int expectedMinutes)
    {
        CandleInterval.TryParse(code, out var interval).ShouldBeTrue();
        interval.Duration.ShouldBe(TimeSpan.FromMinutes(expectedMinutes));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("5m")]
    [InlineData("1w")]
    public void TryParse_rejects_unknown_codes(string? code) => CandleInterval.TryParse(code, out _).ShouldBeFalse();
}
