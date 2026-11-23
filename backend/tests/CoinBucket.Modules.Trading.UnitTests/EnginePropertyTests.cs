using System.Text.Json;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Domain.Orders;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>
/// Property tests (TRD-003 acceptance): over many random command sequences —
/// (1) book invariants hold after every command (sorted levels, FIFO, never crossed, qty rules),
/// (2) replaying the tail of a sequence onto an engine restored from a MID-RUN SNAPSHOT reproduces the
///     live engine bit-for-bit: same events (trade ids included), same final state, same counters,
/// (3) every command JSON-round-trips through the log contract,
/// (4) trade ids stay unique across entire runs.
///
/// Commands are decoded from the seeded PRNG (see <see cref="SeededRandom"/>), and cancel/amend targets are
/// chosen from the LIVE engine's open orders — both engines hold identical state at every step, so the
/// decoded command sequence is a pure function of the seed.
/// </summary>
public class EnginePropertyTests
{
    private const int Runs = 100;
    private const int MaxLength = 200;

    private static readonly Guid[] Users = [TestBook.Alice, TestBook.Alice, TestBook.Bob];

    private static (
        int Kind,
        OrderSide Side,
        int PriceTick,
        int QtyLots,
        Guid User,
        TimeInForce Tif,
        SelfTradePreventionMode Stp,
        int Pick
    ) Decode(SeededRandom random) =>
        (
            Kind: random.Next(5),
            Side: random.Next(2) == 0 ? OrderSide.Buy : OrderSide.Sell,
            PriceTick: 95 + random.Next(11),
            QtyLots: 1 + random.Next(4),
            User: Users[random.Next(3)],
            Tif: (TimeInForce)(random.Next(4) + 1),
            Stp: (SelfTradePreventionMode)(random.Next(4) + 1),
            Pick: random.Next(7)
        );

    private static EngineCommand NextCommand(MatchingEngine engine, SeededRandom random)
    {
        var d = Decode(random);
        var open = engine.Book.AllOrders.Concat(engine.Stops).ToList();
        return d.Kind switch
        {
            0 => TestBook.Place(d.Side, d.PriceTick, d.QtyLots, d.User, d.Tif, d.Stp),
            1 => TestBook.Place(d.Side, 0, d.QtyLots, d.User, type: OrderType.Market, stp: d.Stp),
            2 => TestBook.Place(
                d.Side,
                d.PriceTick + 2,
                d.QtyLots,
                d.User,
                tif: d.Tif,
                stp: d.Stp,
                type: OrderType.StopLimit,
                stopPriceTicks: d.PriceTick
            ),
            3 when open.Count > 0 => TestBook.Cancel(random.Pick(open).OrderId),
            4 when open.Count > 0 => TestBook.Amend(random.Pick(open).OrderId, d.QtyLots),
            _ => TestBook.Place(d.Side, d.PriceTick, d.QtyLots, d.User, d.Tif, d.Stp),
        };
    }

    private static List<EngineCommand> BuildCommands(SeededRandom random)
    {
        var engine = TestBook.NewEngine();
        var commands = new List<EngineCommand>();
        var length = 1 + random.Next(MaxLength);
        for (var i = 0; i < length; i++)
        {
            var command = NextCommand(engine, random);
            commands.Add(command);
            engine.Apply(command);
        }

        return commands;
    }

    [Fact]
    public void Book_invariants_hold_after_any_command_sequence()
    {
        ForEachSeed(random =>
        {
            var engine = TestBook.NewEngine();
            var tradeIds = new HashSet<Guid>();
            foreach (var command in BuildCommands(random))
            {
                foreach (var engineEvent in engine.Apply(command).Events)
                {
                    if (engineEvent is TradeExecuted trade)
                    {
                        tradeIds.Add(trade.TradeId).ShouldBeTrue($"duplicate trade id {trade.TradeId}");
                        trade.Quantity.ShouldBeGreaterThan(0);
                        trade.Price.ShouldBeGreaterThan(0);
                    }
                }

                CheckInvariants(engine);
            }
        });
    }

    [Fact]
    public void Replay_from_mid_snapshot_reproduces_live_state_and_events_bit_for_bit()
    {
        ForEachSeed(random =>
        {
            var commands = BuildCommands(random);
            if (commands.Count < 2)
            {
                return;
            }

            var cut = commands.Count / 2;

            // Live run: apply the head, snapshot AT THE CUT, then apply the tail.
            var live = TestBook.NewEngine();
            foreach (var command in commands.Take(cut))
            {
                live.Apply(command);
            }

            var snapshotJson = JsonSerializer.Serialize(live.CaptureState());

            var liveTailEvents = new List<EngineEvent>();
            foreach (var command in commands.Skip(cut))
            {
                liveTailEvents.AddRange(live.Apply(command).Events);
            }

            // Snapshot path: restore from the cut snapshot and replay the tail.
            var restored = MatchingEngine.Restore(
                TestBook.Config,
                JsonSerializer.Deserialize<EngineSnapshotState>(snapshotJson)!
            );
            var tailEvents = new List<EngineEvent>();
            foreach (var command in commands.Skip(cut))
            {
                tailEvents.AddRange(restored.Apply(command).Events);
            }

            tailEvents.Count.ShouldBe(liveTailEvents.Count);
            for (var i = 0; i < tailEvents.Count; i++)
            {
                tailEvents[i].ShouldBe(liveTailEvents[i], $"event {i} diverged — replay is not deterministic");
            }

            JsonSerializer.Serialize(restored.CaptureState()).ShouldBe(JsonSerializer.Serialize(live.CaptureState()));
            restored.Sequence.ShouldBe(live.Sequence);
            restored.TradeSequence.ShouldBe(live.TradeSequence);
            restored.LastTradePrice.ShouldBe(live.LastTradePrice);
        });
    }

    [Fact]
    public void Every_command_round_trips_through_the_log_json_contract()
    {
        ForEachSeed(random =>
        {
            foreach (var command in BuildCommands(random))
            {
                var json = JsonSerializer.Serialize<EngineCommand>(command);
                JsonSerializer.Deserialize<EngineCommand>(json).ShouldBe(command);
            }
        });
    }

    [Fact]
    public void Snapshot_json_round_trips_losslessly_at_any_point()
    {
        ForEachSeed(random =>
        {
            var engine = TestBook.NewEngine();
            foreach (var command in BuildCommands(random))
            {
                engine.Apply(command);
                var json = JsonSerializer.Serialize(engine.CaptureState());
                var restored = MatchingEngine.Restore(
                    TestBook.Config,
                    JsonSerializer.Deserialize<EngineSnapshotState>(json)!
                );
                JsonSerializer.Serialize(restored.CaptureState()).ShouldBe(json);
            }
        });
    }

    private static void ForEachSeed(Action<SeededRandom> run)
    {
        for (long seed = 1; seed <= Runs; seed++)
        {
            try
            {
                run(new SeededRandom(unchecked((long)((ulong)seed * 0x9E3779B97F4A7C15UL))));
            }
            catch (Exception ex)
            {
                // Wrap so failures name the seed that reproduced them.
                throw new Xunit.Sdk.XunitException($"seed {seed}: {ex.Message}", ex);
            }
        }
    }

    private static void CheckInvariants(MatchingEngine engine)
    {
        var bids = engine.Book.BidLevels.ToList();
        var asks = engine.Book.AskLevels.ToList();

        for (var i = 1; i < bids.Count; i++)
        {
            bids[i - 1].Key.ShouldBeGreaterThan(bids[i].Key); // strictly descending
        }

        for (var i = 1; i < asks.Count; i++)
        {
            asks[i - 1].Key.ShouldBeLessThan(asks[i].Key); // strictly ascending
        }

        if (bids.Count > 0 && asks.Count > 0)
        {
            bids[0].Key.ShouldBeLessThan(asks[0].Key); // never locked/crossed
        }

        foreach (var side in new[] { bids, asks })
        {
            foreach (var (price, level) in side)
            {
                level.Count.ShouldBeGreaterThan(0); // no empty levels linger
                long previousArrival = 0;
                foreach (var order in level)
                {
                    order.Price.ShouldBe(price);
                    order.Remaining.ShouldBeGreaterThan(0);
                    order.FilledQuantity.ShouldBeGreaterThanOrEqualTo(0);
                    order.Status.ShouldBeOneOf(OrderStatus.New, OrderStatus.PartiallyFilled);
                    order.ArrivalSequence.ShouldBeGreaterThanOrEqualTo(previousArrival); // FIFO within level
                    previousArrival = order.ArrivalSequence;
                }
            }
        }

        foreach (var stop in engine.Stops)
        {
            stop.Status.ShouldBe(OrderStatus.SuspendedPendingTrigger);
            stop.Remaining.ShouldBeGreaterThan(0);
        }
    }
}
