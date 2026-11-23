using CoinBucket.Modules.Trading.Domain;

namespace CoinBucket.Modules.Trading.UnitTests;

public class ScaledAmountTests
{
    [Fact]
    public void Exact_decimals_convert_to_scaled_and_back()
    {
        ScaledAmount.ToScaled(0.01m, 8).ShouldBe(1_000_000L);
        ScaledAmount.ToScaled(1m, 8).ShouldBe(100_000_000L);
        ScaledAmount.ToDecimal(1_000_000L, 8).ShouldBe(0.01m);
        ScaledAmount.ToDecimal(123_456_789L, 8).ShouldBe(1.23456789m);
    }

    [Fact]
    public void Non_representable_values_are_rejected()
    {
        ScaledAmount.TryToScaled(0.000000015m, 8, out _).ShouldBeFalse(); // 9th decimal
        ScaledAmount.TryToScaled(1.5m, 0, out _).ShouldBeFalse();
        ScaledAmount.TryToScaled(0.123456789m, 8, out _).ShouldBeFalse();
        ScaledAmount.TryToScaled(0.12345678m, 8, out _).ShouldBeTrue();
        ScaledAmount.TryToScaled(0.00000001m, 8, out _).ShouldBeTrue();
    }

    [Fact]
    public void To_decimal_round_trips_any_scaled_long()
    {
        var random = new SeededRandom(42);
        for (var i = 0; i < 10_000; i++)
        {
            var value = random.NextLong();
            var decoded = ScaledAmount.ToDecimal(value, 8);
            ScaledAmount.TryToScaled(decoded, 8, out var reScaled).ShouldBeTrue();
            reScaled.ShouldBe(value);
        }
    }

    [Fact]
    public void Deterministic_trade_ids_are_stable_and_distinct()
    {
        var ts = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var first = DeterministicIds.NewTradeId("BTCUSDT", ts, 7);
        first.ShouldBe(DeterministicIds.NewTradeId("BTCUSDT", ts, 7)); // pure function of inputs
        first.ShouldNotBe(DeterministicIds.NewTradeId("BTCUSDT", ts, 8)); // sequence differs
        first.ShouldNotBe(DeterministicIds.NewTradeId("ETHUSDT", ts, 7)); // pair differs
        first.ShouldNotBe(DeterministicIds.NewTradeId("BTCUSDT", ts.AddMilliseconds(1), 7)); // time differs
    }
}
