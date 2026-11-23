using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>
/// Shared fixtures for engine tests: a pair with tick 0.01 / step 0.1 / minNotional 0.01 (scale 8) and
/// helpers to build commands in scaled units — priceTicks are TICK counts ($0.01 each), quantitySteps are
/// LOT counts (0.1 each). Timestamps advance deterministically so trade ids never collide.
/// </summary>
public static class TestBook
{
    public static readonly PairConfig Config = PairConfig.Create(
        "TESTUSDT",
        tickSize: 0.01m,
        stepSize: 0.1m,
        minNotional: 0.01m
    );

    public static readonly long Tick = ScaledAmount.ToScaled(0.01m, 8); // 1_000_000
    public static readonly long Step = ScaledAmount.ToScaled(0.1m, 8); // 10_000_000

    public static readonly Guid Alice = Guid.Parse("00000000-0000-0000-0000-0000000000a1");
    public static readonly Guid Bob = Guid.Parse("00000000-0000-0000-0000-0000000000b2");
    public static readonly Guid Carl = Guid.Parse("00000000-0000-0000-0000-0000000000c3");

    private static long _commandCounter;

    public static DateTimeOffset Ts() =>
        new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero).AddMinutes(_commandCounter++);

    public static PlaceOrderCommand Place(
        OrderSide side,
        long priceTicks,
        long quantitySteps,
        Guid userId,
        TimeInForce tif = TimeInForce.Gtc,
        SelfTradePreventionMode stp = SelfTradePreventionMode.CancelNewest,
        OrderType type = OrderType.Limit,
        long? stopPriceTicks = null,
        Guid? orderId = null
    ) =>
        new(
            Guid.CreateVersion7(),
            Ts(),
            orderId ?? Guid.CreateVersion7(),
            userId,
            null,
            side,
            type,
            tif,
            stp,
            priceTicks is 0 && type == OrderType.Market ? null : priceTicks * Tick,
            stopPriceTicks * Tick,
            quantitySteps * Step
        );

    public static CancelOrderCommand Cancel(Guid orderId) => new(Guid.CreateVersion7(), Ts(), orderId);

    public static AmendQuantityCommand Amend(Guid orderId, long newQuantitySteps) =>
        new(Guid.CreateVersion7(), Ts(), orderId, newQuantitySteps * Step);

    public static ExpireOrderCommand Expire(Guid orderId) => new(Guid.CreateVersion7(), Ts(), orderId);

    public static MatchingEngine NewEngine() => new(Config);

    public static List<EngineEvent> Apply(MatchingEngine engine, EngineCommand command) =>
        [.. engine.Apply(command).Events];

    public static IEnumerable<T> OfType<T>(IEnumerable<EngineEvent> events)
        where T : EngineEvent => events.OfType<T>();
}
