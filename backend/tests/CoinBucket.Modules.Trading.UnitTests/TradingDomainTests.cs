using CoinBucket.Modules.Trading.Domain.Fees;
using CoinBucket.Modules.Trading.Domain.Orders;
using CoinBucket.Modules.Trading.Domain.Projections;
using CoinBucket.Modules.Trading.Domain.TradingPairs;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>TRD-001 pair configuration and TRD-008 fee tier invariants.</summary>
public class PairAndFeeTierTests
{
    [Fact]
    public void Create_normalizes_symbols_and_validates_filters()
    {
        var pair = TradingPair.Create(" btcusdt ", "btc", "USDT", 0.01m, 0.000001m, 10m);
        pair.Symbol.ShouldBe("BTCUSDT");
        pair.BaseAsset.ShouldBe("BTC");
        pair.QuoteAsset.ShouldBe("USDT");
        pair.Status.ShouldBe(PairStatus.Trading);
        pair.BandPercent.ShouldBe(10m);
        pair.BasePrecision.ShouldBe(8);
        pair.QuotePrecision.ShouldBe(6);
    }

    [Fact]
    public void Create_rejects_non_positive_filters()
    {
        Should.Throw<ArgumentException>(() => TradingPair.Create("BTCUSDT", "BTC", "USDT", 0m, 0.001m, 10m));
        Should.Throw<ArgumentException>(() => TradingPair.Create("BTCUSDT", "BTC", "USDT", 0.01m, 0m, 10m));
        Should.Throw<ArgumentException>(() => TradingPair.Create("BTCUSDT", "BTC", "USDT", 0.01m, 0.001m, -1m));
    }

    [Fact]
    public void Create_rejects_bad_symbols()
    {
        Should.Throw<ArgumentException>(() => TradingPair.Create("BTC-USDT", "BTC", "USDT", 0.01m, 0.001m, 10m));
        Should.Throw<ArgumentException>(() => TradingPair.Create("", "BTC", "USDT", 0.01m, 0.001m, 10m));
        Should.Throw<ArgumentException>(() => TradingPair.Create("BTCUSDT", "BTC", "BTC", 0.01m, 0.001m, 10m));
    }

    [Fact]
    public void Halt_and_resume_flip_status_and_touch_updated_at()
    {
        var pair = TradingPair.Create(
            "BTCUSDT",
            "BTC",
            "USDT",
            0.01m,
            0.001m,
            10m,
            createdAt: DateTimeOffset.UnixEpoch
        );
        var at = DateTimeOffset.UtcNow;
        pair.Halt(at);
        pair.Status.ShouldBe(PairStatus.Halted);
        pair.UpdatedAt.ShouldBe(at);
        pair.Resume(at.AddSeconds(1));
        pair.Status.ShouldBe(PairStatus.Trading);
    }

    [Fact]
    public void Default_fee_schedule_covers_tiers_zero_through_nine()
    {
        var schedule = FeeTier.DefaultSchedule();
        schedule.Count.ShouldBe(10);
        schedule.Select(t => t.Tier).ShouldBe([0, 1, 2, 3, 4, 5, 6, 7, 8, 9]);
        schedule[0].VolumeThresholdUsd.ShouldBe(0m);
        schedule.ShouldAllBe(t => t.MakerBps >= 0 && t.TakerBps <= FeeTier.MaxBps);
        schedule.ShouldAllBe(t => t.MakerBps <= t.TakerBps); // maker never pays more than taker
    }

    [Fact]
    public void FeeTier_rejects_out_of_range_rates() =>
        Should.Throw<ArgumentOutOfRangeException>(() => FeeTier.Create(0, 0m, -1, 10));
}

/// <summary>Order projection lifecycle: fills consume locks, amends release, terminal states.</summary>
public class OrderRecordTests
{
    private static OrderRecord BuyLimit(decimal quantity, decimal price) =>
        OrderRecord.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BTCUSDT",
            "cid-1",
            OrderSide.Buy,
            OrderType.Limit,
            TimeInForce.Gtc,
            SelfTradePreventionMode.CancelNewest,
            price,
            null,
            quantity,
            quantity * price,
            0m,
            DateTimeOffset.UnixEpoch
        );

    [Fact]
    public void Fill_consumes_the_quote_lock_and_completes_the_order()
    {
        var order = BuyLimit(1m, 100m); // locked 100 USDT
        order.ApplyFill(0.4m, 40m).ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.PartiallyFilled);
        order.FilledQuantity.ShouldBe(0.4m);
        order.FilledNotional.ShouldBe(40m);
        order.LockedQuote.ShouldBe(60m);

        order.ApplyFill(0.6m, 60m).ShouldBeTrue();
        order.Status.ShouldBe(OrderStatus.Filled);
        order.IsTerminal.ShouldBeTrue();
        order.LockedQuote.ShouldBe(0m);
    }

    [Fact]
    public void Overfill_is_rejected_idempotently()
    {
        var order = BuyLimit(1m, 100m);
        order.ApplyFill(1m, 100m).ShouldBeTrue();
        order.ApplyFill(0.1m, 10m).ShouldBeFalse(); // replay/overfill never advances state
        order.FilledQuantity.ShouldBe(1m);
    }

    [Fact]
    public void Market_buy_lock_never_goes_negative_when_fills_cost_more()
    {
        var order = OrderRecord.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "BTCUSDT",
            null,
            OrderSide.Buy,
            OrderType.Market,
            TimeInForce.Gtc,
            SelfTradePreventionMode.CancelNewest,
            null,
            null,
            1m,
            100m, // estimate lock below actual cost (buffer shortfall guard)
            0m,
            DateTimeOffset.UnixEpoch
        );
        order.ApplyFill(1m, 101m).ShouldBeTrue();
        order.LockedQuote.ShouldBe(0m);
    }

    [Fact]
    public void Amend_down_and_cancel_reasons_set_terminal_state()
    {
        var order = BuyLimit(1m, 100m);
        order.AmendQuantity(0.5m);
        order.Quantity.ShouldBe(0.5m);
        order.Status.ShouldBe(OrderStatus.New);

        order.Cancel(OrderCancelReason.Requested, DateTimeOffset.UnixEpoch.AddSeconds(1));
        order.Status.ShouldBe(OrderStatus.Canceled);
        order.CancelReason.ShouldBe(OrderCancelReason.Requested);
        order.IsTerminal.ShouldBeTrue();
    }
}
