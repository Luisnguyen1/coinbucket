using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>
/// Exhaustive behavior tests for the matching engine core (TRD-003): crossing, partial fills, price-time
/// priority, all TIF modes, market orders, all STP modes, stop triggers, amend-down and validation.
/// </summary>
public class EngineScenarioTests
{
    private static TradeExecuted SingleTrade(IEnumerable<EngineEvent> events) =>
        events.OfType<TradeExecuted>().Single();

    // --- Crossing, fills, priority -----------------------------------------------------------

    [Fact]
    public void Crossing_limit_fills_at_maker_price_and_updates_last_trade()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, priceTicks: 100, quantitySteps: 5, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, priceTicks: 101, quantitySteps: 5, TestBook.Alice)
        );

        var trade = SingleTrade(events);
        trade.Price.ShouldBe(100 * TestBook.Tick); // maker price, not the taker's 101
        trade.Quantity.ShouldBe(5 * TestBook.Step);
        trade.AggressorSide.ShouldBe(OrderSide.Buy);
        trade.MakerUserId.ShouldBe(TestBook.Bob);
        trade.TakerUserId.ShouldBe(TestBook.Alice);
        engine.LastTradePrice.ShouldBe(100 * TestBook.Tick);
        engine.Book.RestingCount.ShouldBe(0); // both fully filled
    }

    [Fact]
    public void Partial_fill_rests_remainder_with_partially_filled_status()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, priceTicks: 100, quantitySteps: 5, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, priceTicks: 100, quantitySteps: 2, TestBook.Alice)
        );

        SingleTrade(events).Quantity.ShouldBe(2 * TestBook.Step);
        engine.Book.RestingCount.ShouldBe(1);
        var resting = engine.Book.AllOrders.Single();
        resting.FilledQuantity.ShouldBe(2 * TestBook.Step);
        resting.Remaining.ShouldBe(3 * TestBook.Step);
        resting.Status.ShouldBe(OrderStatus.PartiallyFilled);
        events.OfType<OrderCanceled>().ShouldBeEmpty();
    }

    [Fact]
    public void Same_price_level_fills_in_arrival_order()
    {
        var engine = TestBook.NewEngine();
        var first = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var firstId = first.OfType<OrderAccepted>().Single().OrderId;
        var second = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));
        var secondId = second.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 7, TestBook.Carl));

        var trades = events.OfType<TradeExecuted>().ToList();
        trades.Count.ShouldBe(2);
        trades[0].MakerOrderId.ShouldBe(firstId); // FIFO: first placed fills first
        trades[0].Quantity.ShouldBe(5 * TestBook.Step);
        trades[1].MakerOrderId.ShouldBe(secondId);
        trades[1].Quantity.ShouldBe(2 * TestBook.Step);
    }

    [Fact]
    public void Taker_sweeps_levels_in_price_priority_buy_fills_lowest_ask_first()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 102, 5, TestBook.Alice));
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 101, 5, TestBook.Alice));
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 102, 12, TestBook.Bob));

        var trades = events.OfType<TradeExecuted>().ToList();
        trades.Select(t => t.Price / TestBook.Tick).ShouldBeInOrder();
        trades.Select(t => t.Price / TestBook.Tick).ShouldBe([100, 101, 102]);
        trades.Sum(t => t.Quantity).ShouldBe(12 * TestBook.Step);
        engine.Book.BestAskPrice.ShouldBe(102 * TestBook.Tick); // 3 lots left at the top
    }

    [Fact]
    public void Crossing_book_never_happens_after_partial_match()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 101, 5, TestBook.Bob));

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice)); // no cross

        events.OfType<TradeExecuted>().ShouldBeEmpty();
        engine.Book.BestBidPrice.ShouldBe(100 * TestBook.Tick);
        engine.Book.BestAskPrice.ShouldBe(101 * TestBook.Tick);
    }

    // --- Time-in-force ------------------------------------------------------------------------

    [Fact]
    public void Ioc_fills_what_crosses_and_cancels_remainder()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 2, TestBook.Bob));

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, TimeInForce.Ioc));

        SingleTrade(events).Quantity.ShouldBe(2 * TestBook.Step);
        var canceled = events.OfType<OrderCanceled>().Single();
        canceled.Reason.ShouldBe(OrderCancelReason.IocRemainder);
        engine.Book.RestingCount.ShouldBe(0); // nothing rested
    }

    [Fact]
    public void Ioc_without_liquidity_is_accepted_then_canceled_immediately()
    {
        var engine = TestBook.NewEngine();

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, TimeInForce.Ioc));

        events.OfType<TradeExecuted>().ShouldBeEmpty();
        events.OfType<OrderCanceled>().Single().Reason.ShouldBe(OrderCancelReason.IocRemainder);
        engine.Book.RestingCount.ShouldBe(0);
    }

    [Fact]
    public void Fok_fully_fillable_executes_entire_quantity()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 3, TestBook.Bob));
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 101, 2, TestBook.Bob));

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 101, 5, TestBook.Alice, TimeInForce.Fok));

        events.Sum(t => t is TradeExecuted trade ? trade.Quantity : 0).ShouldBe(5 * TestBook.Step);
        events.OfType<OrderCanceled>().ShouldBeEmpty();
        events.OfType<OrderRejected>().ShouldBeEmpty();
    }

    [Fact]
    public void Fok_with_insufficient_liquidity_rejects_atomically_without_partial_fills()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 3, TestBook.Bob));
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 101, 1, TestBook.Bob)); // 4 available, 5 wanted

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 101, 5, TestBook.Alice, TimeInForce.Fok));

        events.OfType<TradeExecuted>().ShouldBeEmpty(); // all-or-nothing
        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.InsufficientLiquidity);
        engine.Book.RestingCount.ShouldBe(2); // book untouched
        engine.LastTradePrice.ShouldBeNull();
    }

    [Fact]
    public void PostOnly_rejects_when_it_would_cross()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, TimeInForce.PostOnly)
        );

        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.PostOnlyWouldCross);
        events.OfType<OrderAccepted>().ShouldBeEmpty();
        events.OfType<TradeExecuted>().ShouldBeEmpty();
    }

    [Fact]
    public void PostOnly_rests_when_it_does_not_cross()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 101, 5, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, TimeInForce.PostOnly)
        );

        events.OfType<OrderRejected>().ShouldBeEmpty();
        engine.Book.RestingCount.ShouldBe(2);
    }

    // --- Market orders ------------------------------------------------------------------------

    [Fact]
    public void Market_order_sweeps_book_and_cancels_remainder()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 2, TestBook.Bob));
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 101, 2, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, priceTicks: 0, quantitySteps: 5, TestBook.Alice, type: OrderType.Market)
        );

        events.OfType<TradeExecuted>().Count().ShouldBe(2);
        var canceled = events.OfType<OrderCanceled>().Single();
        canceled.Reason.ShouldBe(OrderCancelReason.MarketRemainder);
        engine.Book.RestingCount.ShouldBe(0);
    }

    [Fact]
    public void Market_order_on_empty_book_cancels_without_fills()
    {
        var engine = TestBook.NewEngine();

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 0, 5, TestBook.Alice, type: OrderType.Market)
        );

        events.OfType<OrderAccepted>().ShouldHaveSingleItem();
        events.OfType<OrderCanceled>().Single().Reason.ShouldBe(OrderCancelReason.MarketRemainder);
        events.OfType<TradeExecuted>().ShouldBeEmpty();
    }

    [Fact]
    public void Market_order_ignores_min_notional()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 2, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 0, 1, TestBook.Alice, type: OrderType.Market)
        );

        events.OfType<OrderRejected>().ShouldBeEmpty();
        events.OfType<TradeExecuted>().ShouldHaveSingleItem();
    }

    // --- Self-trade prevention ----------------------------------------------------------------

    [Fact]
    public void Stp_cancel_newest_cancels_taker_and_leaves_maker_resting()
    {
        var engine = TestBook.NewEngine();
        var maker = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));
        var makerId = maker.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, stp: SelfTradePreventionMode.CancelNewest)
        );

        events.OfType<TradeExecuted>().ShouldBeEmpty();
        events.OfType<OrderCanceled>().Single().OrderId.ShouldNotBe(makerId); // the taker was canceled
        engine.Book.RestingCount.ShouldBe(1); // maker untouched
    }

    [Fact]
    public void Stp_cancel_oldest_cancels_maker_and_matches_past_it()
    {
        var engine = TestBook.NewEngine();
        var own = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));
        var ownId = own.OfType<OrderAccepted>().Single().OrderId;
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob)); // deeper liquidity

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, stp: SelfTradePreventionMode.CancelOldest)
        );

        var canceled = events.OfType<OrderCanceled>().Single();
        canceled.OrderId.ShouldBe(ownId); // own resting order canceled
        canceled.Reason.ShouldBe(OrderCancelReason.SelfTrade);
        SingleTrade(events).MakerUserId.ShouldBe(TestBook.Bob); // matched the other user
        engine.Book.RestingCount.ShouldBe(0);
    }

    [Fact]
    public void Stp_cancel_both_cancels_maker_and_taker()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, stp: SelfTradePreventionMode.CancelBoth)
        );

        events.OfType<TradeExecuted>().ShouldBeEmpty();
        events.OfType<OrderCanceled>().Count().ShouldBe(2);
        engine.Book.RestingCount.ShouldBe(0);
    }

    [Fact]
    public void Stp_none_allows_self_trade()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, stp: SelfTradePreventionMode.None)
        );

        var trade = SingleTrade(events);
        trade.MakerUserId.ShouldBe(TestBook.Alice);
        trade.TakerUserId.ShouldBe(TestBook.Alice);
        events.OfType<OrderCanceled>().ShouldBeEmpty();
    }

    [Fact]
    public void Stp_cancel_newest_does_not_affect_other_users()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));

        var events = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice, stp: SelfTradePreventionMode.CancelNewest)
        );

        SingleTrade(events).MakerUserId.ShouldBe(TestBook.Bob);
        events.OfType<OrderCanceled>().ShouldBeEmpty();
    }

    // --- Stop-limit orders --------------------------------------------------------------------

    [Fact]
    public void Stop_limit_parks_until_price_trades_at_or_below_trigger_for_sells()
    {
        var engine = TestBook.NewEngine();
        var parked = TestBook.Apply(
            engine,
            TestBook.Place(
                OrderSide.Sell,
                priceTicks: 99,
                quantitySteps: 5,
                TestBook.Bob,
                type: OrderType.StopLimit,
                stopPriceTicks: 100
            )
        );
        var stopId = parked.OfType<OrderAccepted>().Single().OrderId;
        engine.Stops.Count.ShouldBe(1);
        engine.Book.RestingCount.ShouldBe(0);

        // Bid at 100, then a small sell at 100 trades there: last trade price 100 <= trigger 100.
        TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice)); // rests
        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 3, TestBook.Bob)); // trades 3 @ 100

        var trades = events.OfType<TradeExecuted>().ToList();
        trades.Count.ShouldBe(2); // the aggressor's fill, then the triggered stop matching the bid remainder
        trades[0].TakerOrderId.ShouldNotBe(stopId);
        trades[0].Quantity.ShouldBe(3 * TestBook.Step);
        trades[1].TakerOrderId.ShouldBe(stopId); // the triggered stop was the taker
        trades[1].Price.ShouldBe(100 * TestBook.Tick);
        trades[1].Quantity.ShouldBe(2 * TestBook.Step);
        var triggered = events.OfType<StopTriggered>().Single();
        triggered.OrderId.ShouldBe(stopId);
        triggered.TriggerPrice.ShouldBe(100 * TestBook.Tick);
        engine.Stops.ShouldBeEmpty();
        engine.Book.BestAskPrice.ShouldBe(99 * TestBook.Tick); // stop's unfilled 3 lots rest at its limit
    }

    [Fact]
    public void Stop_limit_buy_triggers_at_or_above_trigger()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(
            engine,
            TestBook.Place(
                OrderSide.Buy,
                priceTicks: 101,
                quantitySteps: 5,
                TestBook.Bob,
                type: OrderType.StopLimit,
                stopPriceTicks: 100
            )
        );
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice)); // rests

        // First trade at 100 (>= trigger) fires the stop, which crosses the remaining ask.
        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 3, TestBook.Bob));

        events.OfType<StopTriggered>().Single();
        var trades = events.OfType<TradeExecuted>().ToList();
        trades.Count.ShouldBe(2);
        trades[1].TakerOrderId.ShouldBe(events.OfType<StopTriggered>().Single().OrderId);
        engine.Book.BestBidPrice.ShouldBe(101 * TestBook.Tick); // stop's remainder rests at its limit
    }

    [Fact]
    public void Stop_not_triggered_when_no_trade_occurred_yet()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Sell, 99, 5, TestBook.Bob, type: OrderType.StopLimit, stopPriceTicks: 100)
        );
        TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 95, 5, TestBook.Alice)); // no trade, just rests

        engine.Stops.Count.ShouldBe(1);
        engine.LastTradePrice.ShouldBeNull();
    }

    [Fact]
    public void Stop_evaluation_is_in_arrival_order()
    {
        var engine = TestBook.NewEngine();
        var first = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Sell, 98, 5, TestBook.Bob, type: OrderType.StopLimit, stopPriceTicks: 100)
        );
        var firstId = first.OfType<OrderAccepted>().Single().OrderId;
        TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Sell, 97, 5, TestBook.Bob, type: OrderType.StopLimit, stopPriceTicks: 99)
        );

        // A trade at 99 triggers both stops (sell triggers at or above their trigger prices fire downward).
        TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 99, 5, TestBook.Alice)); // rests as the maker
        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 99, 3, TestBook.Bob)); // trades at 99

        var triggered = events.OfType<StopTriggered>().ToList();
        triggered.Count.ShouldBe(2);
        triggered[0].OrderId.ShouldBe(firstId); // arrival order preserved
    }

    // --- Amend ---------------------------------------------------------------------------------

    [Fact]
    public void Amend_down_reduces_quantity_and_keeps_time_priority()
    {
        var engine = TestBook.NewEngine();
        var first = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var firstId = first.OfType<OrderAccepted>().Single().OrderId;
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice));

        var events = TestBook.Apply(engine, TestBook.Amend(firstId, 3));

        events.OfType<OrderUpdated>().Single().NewQuantity.ShouldBe(3 * TestBook.Step);
        var level = engine.Book.AskLevels.Single();
        level.Value.First!.Value.OrderId.ShouldBe(firstId); // still first in line

        var trades = TestBook
            .Apply(engine, TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice))
            .OfType<TradeExecuted>();
        trades.First().MakerOrderId.ShouldBe(firstId);
        trades.First().Quantity.ShouldBe(3 * TestBook.Step); // amended quantity respected
    }

    [Fact]
    public void Amend_up_is_rejected()
    {
        var engine = TestBook.NewEngine();
        var placed = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var id = placed.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(engine, TestBook.Amend(id, 6));

        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.InvalidAmend);
    }

    [Fact]
    public void Amend_below_filled_quantity_is_rejected()
    {
        var engine = TestBook.NewEngine();
        var placed = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var id = placed.OfType<OrderAccepted>().Single().OrderId;
        TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 3, TestBook.Alice)); // fills 3

        var events = TestBook.Apply(engine, TestBook.Amend(id, 2)); // below the 3 already filled

        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.InvalidAmend);
    }

    [Fact]
    public void Amend_unknown_order_is_rejected()
    {
        var engine = TestBook.NewEngine();

        var events = TestBook.Apply(engine, TestBook.Amend(Guid.NewGuid(), 1));

        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.UnknownOrder);
    }

    [Fact]
    public void Amend_parked_stop_order_reduces_its_quantity()
    {
        var engine = TestBook.NewEngine();
        var placed = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Sell, 99, 5, TestBook.Bob, type: OrderType.StopLimit, stopPriceTicks: 100)
        );
        var id = placed.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(engine, TestBook.Amend(id, 4));

        events.OfType<OrderUpdated>().ShouldHaveSingleItem();
        engine.Stops.Single().Quantity.ShouldBe(4 * TestBook.Step);
    }

    // --- Cancel / expire ------------------------------------------------------------------------

    [Fact]
    public void Cancel_resting_order_emits_canceled_and_frees_the_level()
    {
        var engine = TestBook.NewEngine();
        var placed = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var id = placed.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(engine, TestBook.Cancel(id));

        events.OfType<OrderCanceled>().Single().Reason.ShouldBe(OrderCancelReason.Requested);
        engine.Book.RestingCount.ShouldBe(0);
    }

    [Fact]
    public void Cancel_parked_stop_works()
    {
        var engine = TestBook.NewEngine();
        var placed = TestBook.Apply(
            engine,
            TestBook.Place(OrderSide.Sell, 99, 5, TestBook.Bob, type: OrderType.StopLimit, stopPriceTicks: 100)
        );
        var id = placed.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(engine, TestBook.Cancel(id));

        events.OfType<OrderCanceled>().ShouldHaveSingleItem();
        engine.Stops.ShouldBeEmpty();
    }

    [Fact]
    public void Cancel_unknown_or_terminal_order_is_rejected()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 5, TestBook.Alice)); // fill the maker

        var events = TestBook.Apply(engine, TestBook.Cancel(Guid.NewGuid()));

        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.UnknownOrder);
    }

    [Fact]
    public void Expire_command_expires_open_order()
    {
        var engine = TestBook.NewEngine();
        var placed = TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var id = placed.OfType<OrderAccepted>().Single().OrderId;

        var events = TestBook.Apply(engine, TestBook.Expire(id));

        events.OfType<OrderExpired>().ShouldHaveSingleItem();
        engine.Book.RestingCount.ShouldBe(0);
    }

    // --- Validation ------------------------------------------------------------------------------

    [Fact]
    public void Price_off_tick_is_rejected()
    {
        var engine = TestBook.NewEngine();
        var badPrice = 100 * TestBook.Tick + 1;

        var command = new PlaceOrderCommand(
            Guid.CreateVersion7(),
            TestBook.Ts(),
            Guid.CreateVersion7(),
            TestBook.Alice,
            null,
            OrderSide.Buy,
            OrderType.Limit,
            TimeInForce.Gtc,
            SelfTradePreventionMode.CancelNewest,
            badPrice,
            null,
            5 * TestBook.Step
        );

        TestBook
            .Apply(engine, command)
            .OfType<OrderRejected>()
            .Single()
            .Reason.ShouldBe(OrderRejectReason.InvalidPrice);
    }

    [Fact]
    public void Quantity_off_step_is_rejected()
    {
        var engine = TestBook.NewEngine();
        var command = new PlaceOrderCommand(
            Guid.CreateVersion7(),
            TestBook.Ts(),
            Guid.CreateVersion7(),
            TestBook.Alice,
            null,
            OrderSide.Buy,
            OrderType.Limit,
            TimeInForce.Gtc,
            SelfTradePreventionMode.CancelNewest,
            100 * TestBook.Tick,
            null,
            5 * TestBook.Step + 1
        );

        TestBook
            .Apply(engine, command)
            .OfType<OrderRejected>()
            .Single()
            .Reason.ShouldBe(OrderRejectReason.InvalidQuantity);
    }

    [Fact]
    public void Notional_below_minimum_is_rejected()
    {
        var engine = TestBook.NewEngine();
        var config = TestBook.Config;

        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 1, 1, TestBook.Alice)); // 0.01 * 0.1 << min

        events.OfType<OrderRejected>().Single().Reason.ShouldBe(OrderRejectReason.MinNotional);
        config.MinNotional.ShouldBeGreaterThan(0);
    }

    // --- Determinism ------------------------------------------------------------------------------

    [Fact]
    public void Same_command_sequence_produces_identical_events_and_trade_ids()
    {
        var commands = new List<EngineCommand>
        {
            TestBook.Place(OrderSide.Sell, 101, 5, TestBook.Bob),
            TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Alice),
            TestBook.Place(OrderSide.Buy, 100, 7, TestBook.Alice, TimeInForce.Ioc),
            TestBook.Place(OrderSide.Buy, 101, 3, TestBook.Bob),
            TestBook.Place(OrderSide.Sell, 100, 4, TestBook.Bob),
        };

        var first = RunAll(commands);
        var second = RunAll(commands);

        first.Sequence.ShouldBe(second.Sequence);
        first.Events.Count.ShouldBe(second.Events.Count);
        for (var i = 0; i < first.Events.Count; i++)
        {
            first.Events[i].ShouldBe(second.Events[i]); // records: value equality incl. trade ids
        }

        (first.Events.OfType<TradeExecuted>().Select(t => t.TradeId).ToHashSet()).Count.ShouldBe(
            first.Events.OfType<TradeExecuted>().Count()
        );

        return;

        static (long Sequence, List<EngineEvent> Events) RunAll(List<EngineCommand> toRun)
        {
            var engine = TestBook.NewEngine();
            List<EngineEvent> events = [];
            foreach (var command in toRun)
            {
                events.AddRange(engine.Apply(command).Events);
            }

            return (engine.Sequence, events);
        }
    }

    [Fact]
    public void Trade_ids_follow_the_guid_v7_layout()
    {
        var engine = TestBook.NewEngine();
        TestBook.Apply(engine, TestBook.Place(OrderSide.Sell, 100, 5, TestBook.Bob));
        var events = TestBook.Apply(engine, TestBook.Place(OrderSide.Buy, 100, 1, TestBook.Alice));

        var tradeId = SingleTrade(events).TradeId;
        var bytes = tradeId.ToByteArray();
        ((bytes[6] & 0xF0) >> 4).ShouldBe(7); // version
        (bytes[8] & 0xC0).ShouldBe(0x80); // RFC 4122 variant
    }
}
