using BenchmarkDotNet.Attributes;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Engine.Benchmarks;

/// <summary>
/// Single-pair throughput benchmarks for the matching engine core (TRD-003 acceptance: ≥ 50k orders/s on a
/// dev machine). Two realistic shapes:
/// - CrossTradeChurn: the steady-state trading loop — a resting maker is consumed by a taker, a new maker
///   rests; exercises match + book insert + book removal per command pair.
/// - PlaceAndCancelResting: book churn with no crossing (deepest SortedDictionary paths).
/// Amounts are scaled integers (scale 8); prices/quantities drawn from a small band to keep book depth realistic.
/// </summary>
[MemoryDiagnoser]
public class MatchingEngineBenchmarks
{
    private const int OpsPerInvoke = 10_000;
    private static readonly Guid MakerUser = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    private static readonly Guid TakerUser = Guid.Parse("00000000-0000-0000-0000-0000000000b2");
    private static readonly DateTimeOffset BaseTime = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly PairConfig _config = PairConfig.Create("BTCTest", 0.01m, 0.001m, 0.01m);
    private readonly long _tick = ScaledAmount.ToScaled(0.01m, 8);
    private readonly long _step = ScaledAmount.ToScaled(0.001m, 8);
    private long _commandSeq;

    private MatchingEngine _engine = null!;

    [GlobalSetup]
    public void Setup() => _engine = new MatchingEngine(_config);

    [Benchmark(Baseline = true, OperationsPerInvoke = OpsPerInvoke)]
    public long CrossTradeChurn()
    {
        var engine = _engine;
        long total = 0;
        for (var i = 0; i < OpsPerInvoke; i++)
        {
            var offset = (i % 7 - 3) * _tick; // a tight band around 100 keeps depth shallow like a hot pair
            var price = 100 * _tick + offset;

            // Taker removes whatever rests at the touch...
            total += engine.Apply(Taker(BuyOrSell(i), price)).Sequence;
            // ...and a fresh maker re-rests at the same touch, keeping the loop steady-state.
            total += engine.Apply(Maker(BuyOrSell(i + 1), price)).Sequence;
        }

        return total;
    }

    [Benchmark(OperationsPerInvoke = OpsPerInvoke)]
    public long PlaceAndCancelResting()
    {
        var engine = _engine;
        long total = 0;
        for (var i = 0; i < OpsPerInvoke; i++)
        {
            var offset = (i % 23 - 11) * _tick; // spread makers over a wider band so levels accumulate
            var price = 110 * _tick + offset;
            var placed = Maker(OrderSide.Buy, price);
            engine.Apply(placed);
            total += engine.Apply(new CancelOrderCommand(NextCommandId(), NextTime(), placed.OrderId)).Sequence;
        }

        return total;
    }

    private static OrderSide BuyOrSell(int i) => i % 2 == 0 ? OrderSide.Buy : OrderSide.Sell;

    private PlaceOrderCommand Maker(OrderSide side, long price) =>
        New(side, price, OrderType.Limit, TimeInForce.Gtc, MakerUser, quantity: 5 * _step);

    private PlaceOrderCommand Taker(OrderSide side, long price) =>
        New(side, price, OrderType.Limit, TimeInForce.Gtc, TakerUser, quantity: 1 * _step);

    private PlaceOrderCommand New(
        OrderSide side,
        long price,
        OrderType type,
        TimeInForce tif,
        Guid user,
        long quantity
    ) =>
        new(
            NextCommandId(),
            NextTime(),
            Guid.CreateVersion7(),
            user,
            null,
            side,
            type,
            tif,
            SelfTradePreventionMode.CancelNewest,
            price,
            null,
            quantity
        );

    private Guid NextCommandId() => Guid.CreateVersion7();

    private DateTimeOffset NextTime() => BaseTime.AddMilliseconds(_commandSeq++);
}
