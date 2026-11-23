using System.Collections.Concurrent;
using System.Text.Json;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.IntegrationTests.Infrastructure;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Infrastructure;
using CoinBucket.Modules.Trading.Infrastructure.Database;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace CoinBucket.IntegrationTests.Trading;

/// <summary>
/// TRD-004 recovery against real PostgreSQL (Testcontainers via the shared API factory; requires Docker):
/// commands acknowledged by one engine host are durable, and a second instance built from the same stores
/// recovers the identical engine state from snapshot + command-log replay — without re-emitting events
/// (downstream exactly-once keys on deterministic trade ids). The kill-9 case is covered by ABANDONING the
/// first host without a graceful stop, so at most the interval snapshots exist and recovery replays the log.
/// </summary>
[Collection(ApiCollection.Name)]
public sealed class EngineRecoveryTests(ApiFactory api)
{
    private static readonly JsonSerializerOptions Json = new();

    private sealed class CollectingSink : IEngineEventSink
    {
        private readonly ConcurrentQueue<EngineEventBatch> _batches = new();

        public IReadOnlyCollection<EngineEventBatch> Batches => _batches.ToArray();

        public ValueTask HandleAsync(EngineEventBatch batch, CancellationToken cancellationToken = default)
        {
            _batches.Enqueue(batch);
            return ValueTask.CompletedTask;
        }

        public async Task WaitForAsync(
            Func<IReadOnlyCollection<EngineEventBatch>, bool> predicate,
            CancellationToken ct
        )
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            while (!predicate(Batches))
            {
                await Task.Delay(50, timeout.Token);
            }
        }
    }

    private static async Task<ServiceProvider> BuildHostAsync(string connectionString, CollectingSink sink)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Database"] = connectionString,
                    ["TradingEngine:Pairs:0"] = "TESTUSDT",
                    ["TradingEngine:DefaultTickSize"] = "0.01",
                    ["TradingEngine:DefaultStepSize"] = "0.1",
                    ["TradingEngine:DefaultMinNotional"] = "0.01",
                    ["TradingEngine:SnapshotCommandInterval"] = "3",
                }
            )
            .Build();

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddLogging(builder => builder.AddProvider(NullLoggerProvider.Instance));
        services.AddSingleton<IEngineEventSink>(sink); // registered first; the module's TryAdd keeps it
        services.AddTradingModule(configuration);
        var provider = services.BuildServiceProvider();

        // The hosted service does not run under a manual provider: create the schema, start explicitly.
        await using (
            var db = await provider.GetRequiredService<IDbContextFactory<TradingDbContext>>().CreateDbContextAsync()
        )
        {
            await db.Database.MigrateAsync();
        }

        return provider;
    }

    [Fact]
    public async Task Acknowledged_commands_recover_identical_state_after_abrupt_shutdown()
    {
        var connectionString = api.Services.GetRequiredService<IConfiguration>().GetConnectionString("Database");
        connectionString.ShouldNotBeNull("the API factory boots a real PostgreSQL container");

        var alice = Guid.NewGuid();
        var bob = Guid.NewGuid();

        // --- Host 1: run a small trading session, then crash (no graceful stop, no final snapshot).
        var sink1 = new CollectingSink();
        var host1 = await BuildHostAsync(connectionString, sink1);
        await using (host1)
        {
            var host = host1.GetRequiredService<TradingEngineHost>();
            var gateway = host1.GetRequiredService<ICommandGateway>();
            await host.StartAsync(TestContext.Current.CancellationToken);

            var acks = new List<EngineCommandAck>();
            acks.Add(await SubmitPlaceAsync(gateway, bob, OrderSide.Sell, 100m, 5m)); // maker rests
            acks.Add(await SubmitPlaceAsync(gateway, alice, OrderSide.Buy, 100m, 2m)); // taker fills 2
            acks.Add(await SubmitPlaceAsync(gateway, alice, OrderSide.Buy, 99m, 5m)); // rests below
            acks.Add(await SubmitPlaceAsync(gateway, bob, OrderSide.Sell, 101m, 5m)); // rests above

            acks.Select(a => a.Sequence).ShouldBe([1L, 2L, 3L, 4L], "sequences are per-pair and gap-free");
            await sink1.WaitForAsync(
                batches => batches.SelectMany(b => b.Events).OfType<TradeExecutedDto>().Any(t => t.Quantity == 2m),
                TestContext.Current.CancellationToken
            );

            // Abandon the host without StopAsync: this is the kill-9 moment.
            var liveState = JsonSerializer.Serialize(host.CaptureState("TESTUSDT").Value);
            var tradeId = sink1.Batches.SelectMany(b => b.Events).OfType<TradeExecutedDto>().Single().TradeId;

            // --- Host 2: recover from the same stores and verify identical state, no re-emitted events.
            var sink2 = new CollectingSink();
            var host2 = await BuildHostAsync(connectionString, sink2);
            await using (host2)
            {
                var recovered = host2.GetRequiredService<TradingEngineHost>();
                var gateway2 = host2.GetRequiredService<ICommandGateway>();
                await recovered.StartAsync(TestContext.Current.CancellationToken);

                var recoveredState = JsonSerializer.Serialize(recovered.CaptureState("TESTUSDT").Value);
                recoveredState.ShouldBe(liveState, "snapshot + log replay must reproduce the live engine bit-for-bit");

                sink2.Batches.ShouldBeEmpty("recovery replays deterministically and must not re-emit events");

                // The recovered engine continues where the crashed one left off.
                var nextAck = await SubmitPlaceAsync(gateway2, alice, OrderSide.Buy, 98m, 5m);
                nextAck.Sequence.ShouldBe(5L);
                tradeId.ShouldNotBe(Guid.Empty);
            }
        }
    }

    private static async Task<EngineCommandAck> SubmitPlaceAsync(
        ICommandGateway gateway,
        Guid userId,
        OrderSide side,
        decimal price,
        decimal quantity
    )
    {
        var result = await gateway.SubmitPlaceAsync(
            new PlaceOrderCommandDto("TESTUSDT", userId, side, OrderType.Limit, TimeInForce.Gtc, quantity, price),
            TestContext.Current.CancellationToken
        );
        result.IsSuccess.ShouldBeTrue($"engine rejected the command: {result.Error?.Code}");
        return result.Value;
    }
}
