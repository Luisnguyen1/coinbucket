using System.Runtime.CompilerServices;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Infrastructure.Engine;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.UnitTests;

/// <summary>
/// ADX-002: the ops dashboard must show pairs as "recovering" while the host replays the log,
/// instead of returning an empty list and raising a false EngineDown alert.
/// </summary>
public sealed class TradingEngineHostStatsTests
{
    [Fact]
    public async Task Stats_report_registered_pairs_as_recovering_until_startup_finishes()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var snapshots = new BlockingSnapshotStore(release.Task);
        var commandLog = new EmptyCommandLog();
        var log = new EngineHostLog(NullLogger<TradingEngineHost>.Instance);
        var host = new TradingEngineHost(
            commandLog,
            snapshots,
            new EngineRecoveryService(commandLog, snapshots, log),
            Options.Create(new TradingEngineOptions { Pairs = ["BTCUSDT", "ETHUSDT"] }),
            TimeProvider.System,
            log,
            new NoopEventSink()
        );

        var startup = host.StartAsync(TestContext.Current.CancellationToken);
        await snapshots.WaitUntilLoadingAsync();

        var recovering = host.GetStats();
        recovering.Select(p => p.Symbol).ShouldBe(["BTCUSDT", "ETHUSDT"]);
        recovering.ShouldAllBe(p => p.Recovering && !p.Available);
        host.EngineEnabled.ShouldBeTrue();

        release.SetResult();
        await startup.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        var ready = host.GetStats();
        ready.ShouldAllBe(p => !p.Recovering && p.Available);

        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private sealed class BlockingSnapshotStore(Task release) : IEngineSnapshotStore
    {
        private readonly TaskCompletionSource _loading = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task WaitUntilLoadingAsync() => _loading.Task;

        public async Task<EngineSnapshotRecord?> LoadLatestAsync(string pair, CancellationToken cancellationToken)
        {
            _loading.TrySetResult();
            await release.WaitAsync(cancellationToken);
            return null;
        }

        public Task SaveAsync(string pair, long lastSequence, string stateJson, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class EmptyCommandLog : ICommandLogStore
    {
        public Task AppendBatchAsync(
            string pair,
            IReadOnlyList<LoggedCommand> commands,
            CancellationToken cancellationToken
        ) => Task.CompletedTask;

        public Task<long> GetMaxSequenceAsync(string pair, CancellationToken cancellationToken) => Task.FromResult(0L);

        public async IAsyncEnumerable<LoggedCommand> ReadAfterAsync(
            string pair,
            long afterSequence,
            [EnumeratorCancellation] CancellationToken cancellationToken = default
        )
        {
            await Task.CompletedTask;
            yield break;
        }
    }

    private sealed class NoopEventSink : IEngineEventSink
    {
        public ValueTask HandleAsync(EngineEventBatch batch, CancellationToken cancellationToken = default) =>
            ValueTask.CompletedTask;
    }
}
