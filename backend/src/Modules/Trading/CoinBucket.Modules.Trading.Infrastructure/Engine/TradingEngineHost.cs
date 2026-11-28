using System.Collections.Concurrent;
using System.Threading.Channels;
using CoinBucket.BuildingBlocks.Domain.Results;
using CoinBucket.Modules.Trading.Application.Abstractions;
using CoinBucket.Modules.Trading.Contracts;
using CoinBucket.Modules.Trading.Domain;
using CoinBucket.Modules.Trading.Domain.Engine;
using CoinBucket.Modules.Trading.Infrastructure.Persistence;
using Microsoft.Extensions.Options;

namespace CoinBucket.Modules.Trading.Infrastructure.Engine;

/// <summary>
/// The engine host (TRD-003-BE4 / TRD-004). One single-threaded command loop per pair: commands land on an
/// unbounded channel, the loop drains a small batch, durably appends it to <c>trading.command_log</c>
/// (write-ahead, group commit) and only then applies the commands to the pair's deterministic matcher.
/// Acknowledged commands survive kill -9; startup recovers each pair from its latest snapshot plus log
/// replay. Engine events never block the matcher: they are pushed to an output channel drained by a single
/// pump task that hands batches to <see cref="IEngineEventSink"/> in per-pair order. Snapshots are taken
/// every N commands / T seconds and on graceful shutdown; snapshot IO runs on its own writer task.
/// </summary>
public sealed class TradingEngineHost
{
    private readonly ICommandLogStore _commandLog;
    private readonly IEngineSnapshotStore _snapshotStore;
    private readonly EngineRecoveryService _recovery;
    private readonly TradingEngineOptions _options;
    private readonly TimeProvider _time;
    private readonly EngineHostLog _log;
    private readonly IEngineEventSink _sink;

    private readonly object _gate = new();
    private readonly Dictionary<string, PairConfig> _registeredPairs = new(StringComparer.Ordinal);
    private readonly Channel<EngineEventEnvelope> _events = Channel.CreateUnbounded<EngineEventEnvelope>(
        new UnboundedChannelOptions { SingleReader = true }
    );
    private readonly Channel<SnapshotWrite> _snapshotWrites = Channel.CreateUnbounded<SnapshotWrite>(
        new UnboundedChannelOptions { SingleReader = true }
    );

    private List<PairState> _pairs = [];
    private Task? _eventPump;
    private Task? _snapshotWriter;
    private volatile int _phase; // 0 = created, 1 = running, 2 = stopped
    private volatile bool _recovering; // true between StartAsync's first recovery and the last pair joining

    public TradingEngineHost(
        ICommandLogStore commandLog,
        IEngineSnapshotStore snapshotStore,
        EngineRecoveryService recovery,
        IOptions<TradingEngineOptions> options,
        TimeProvider time,
        EngineHostLog log,
        IEngineEventSink sink
    )
    {
        _commandLog = commandLog;
        _snapshotStore = snapshotStore;
        _recovery = recovery;
        _options = options.Value;
        _time = time;
        _log = log;
        _sink = sink;
    }

    public IReadOnlyList<string> Pairs
    {
        get
        {
            lock (_gate)
            {
                return RunningPairs().Select(p => p.Config.Symbol).ToArray();
            }
        }
    }

    /// <summary>ADX-002: true khi host đã khởi động; trạng thái khôi phục của từng cặp nằm trong <see cref="GetStats"/>.</summary>
    public bool EngineEnabled => _phase == 1;

    /// <summary>
    /// ADX-002: ảnh chụp số liệu vận hành của từng cặp. Chỉ đọc bộ đếm in-memory, không chạm database.
    /// Trước khi host chạy và trong lúc khôi phục, trả về mọi cặp sẽ chạy (options + đã đăng ký) với cờ
    /// <c>Recovering</c>.
    /// </summary>
    public IReadOnlyList<EnginePairStats> GetStats()
    {
        PairState[] states;
        PairConfig[] configs;
        bool recovering;
        lock (_gate)
        {
            states = [.. _pairs];
            recovering = _recovering || _phase == 0;
            configs = recovering ? [.. BuildConfigs()] : [];
        }

        // Đang khôi phục (hoặc chưa start): engine chưa sẵn sàng cho mọi cặp sẽ chạy.
        if (recovering)
        {
            var now = _time.GetUtcNow();
            var bySymbol = states.ToDictionary(s => s.Config.Symbol, StringComparer.Ordinal);
            return
            [
                .. configs
                    .OrderBy(c => c.Symbol, StringComparer.Ordinal)
                    .Select(c =>
                        bySymbol.TryGetValue(c.Symbol, out var state)
                            ? state.ToStats(false, now) with
                            {
                                Recovering = true,
                            }
                            : new EnginePairStats(c.Symbol, false, true, 0, 0, 0, 0, 0, null)
                    ),
            ];
        }

        return [.. states.Select(s => s.ToStats(_phase == 1, _time.GetUtcNow()))];
    }

    /// <summary>Registers or replaces a pair's config. Must be called before <see cref="StartAsync"/>.</summary>
    public void RegisterPair(PairConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        lock (_gate)
        {
            if (_phase != 0)
            {
                throw new InvalidOperationException(
                    $"The engine host is already running; pair '{config.Symbol}' cannot be registered."
                );
            }

            _registeredPairs[config.Symbol] = config;
        }
    }

    public bool TryGetPairConfig(string pair, out PairConfig config)
    {
        lock (_gate)
        {
            foreach (var state in _pairs)
            {
                if (string.Equals(state.Config.Symbol, pair, StringComparison.Ordinal))
                {
                    config = state.Config;
                    return true;
                }
            }
        }

        config = null!;
        return false;
    }

    /// <summary>Snapshot of a pair's live engine state (book + stops + counters). Useful for projections and tests.</summary>
    public Result<EngineSnapshotState> CaptureState(string pair)
    {
        lock (_gate)
        {
            var state = _pairs.FirstOrDefault(p => p.Config.Symbol == pair);
            return state is null
                ? Result.Failure<EngineSnapshotState>(TradingErrors.PairNotRegistered(pair))
                : Result.Success(state.Engine.CaptureState());
        }
    }

    /// <summary>
    /// Boots one more pair while the host is already running (TRD-001 admin pair creation). Recovery runs
    /// like at startup (empty log for a fresh pair), the pair's loop joins the others, and the pair list is
    /// copy-on-write so concurrent SubmitAsync/CaptureState readers stay safe. Callers must serialize calls
    /// per symbol. Before <see cref="StartAsync"/> this is just <see cref="RegisterPair"/>.
    /// </summary>
    public async Task<bool> TryStartPairAsync(PairConfig config, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(config);

        lock (_gate)
        {
            if (_phase == 0)
            {
                RegisterPair(config);
                return true;
            }

            if (_phase != 1 || _recovering)
            {
                return false;
            }

            if (_pairs.Any(p => string.Equals(p.Config.Symbol, config.Symbol, StringComparison.Ordinal)))
            {
                return true;
            }
        }

        var engine = await _recovery.RecoverAsync(config, cancellationToken).ConfigureAwait(false);
        var state = new PairState
        {
            Config = config,
            Engine = engine,
            Channel = Channel.CreateUnbounded<CommandEnvelope>(new UnboundedChannelOptions { SingleReader = true }),
            LastSnapshotAt = _time.GetUtcNow(),
        };

        lock (_gate)
        {
            if (_phase != 1)
            {
                return false; // shutting down concurrently: the channel never runs; nothing was applied.
            }

            state.Loop = Task.Run(() => RunPairLoopAsync(state));
            _pairs = [.. _pairs, state];
        }

        _log.PairStarted(config.Symbol);
        return true;
    }

    /// <summary>
    /// Recovers every pair (snapshot + log replay) and starts its loop. Idempotent-safe: throws if already
    /// started. Called by the hosted service on startup.
    /// </summary>
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        List<PairConfig> configs;
        lock (_gate)
        {
            if (_phase != 0)
            {
                throw new InvalidOperationException("The trading engine host was already started.");
            }

            configs = BuildConfigs();
            _phase = 1; // set before spawning loops so SubmitAsync works as soon as they run
            _recovering = true;
        }

        var startedAt = _time.GetTimestamp();
        var states = new List<PairState>(configs.Count);
        foreach (var config in configs)
        {
            var engine = await _recovery.RecoverAsync(config, cancellationToken).ConfigureAwait(false);
            var state = new PairState
            {
                Config = config,
                Engine = engine,
                Channel = Channel.CreateUnbounded<CommandEnvelope>(new UnboundedChannelOptions { SingleReader = true }),
                LastSnapshotAt = _time.GetUtcNow(),
            };
            state.Loop = Task.Run(() => RunPairLoopAsync(state));
            states.Add(state);
        }

        lock (_gate)
        {
            _pairs = states;
            _eventPump = Task.Run(RunEventPumpAsync);
            _snapshotWriter = Task.Run(RunSnapshotWriterAsync);
            _recovering = false;
        }

        _log.HostStarted(states.Count, _time.GetElapsedTime(startedAt).Milliseconds);
    }

    /// <summary>Graceful drain: processes every queued command, writes final snapshots, flushes events, stops.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        List<PairState> pairs;
        Task? pump;
        Task? writer;
        lock (_gate)
        {
            if (_phase != 1)
            {
                return;
            }

            _phase = 2;
            pairs = _pairs;
            pump = _eventPump;
            writer = _snapshotWriter;
        }

        var startedAt = _time.GetTimestamp();
        var timeout = TimeSpan.FromSeconds(_options.ShutdownTimeoutSeconds);

        // Complete the writers: loops drain whatever is queued (durably), take a final snapshot and exit.
        foreach (var pair in pairs)
        {
            pair.Channel.Writer.TryComplete();
        }

        var drain = Task.WhenAll(pairs.Select(p => p.Loop));
        if (await Task.WhenAny(drain, Task.Delay(timeout, cancellationToken)).ConfigureAwait(false) != drain)
        {
            // The matching loops are pure CPU + log appends; exceeding the budget means the database is gone.
            foreach (var pair in pairs)
            {
                pair.Halt();
            }
        }

        // Loops are done: no more events or snapshots can be produced. Flush both pipelines.
        _events.Writer.TryComplete();
        _snapshotWrites.Writer.TryComplete();
        var flush = Task.WhenAll(pump ?? Task.CompletedTask, writer ?? Task.CompletedTask);
        if (await Task.WhenAny(flush, Task.Delay(timeout, cancellationToken)).ConfigureAwait(false) != flush)
        {
            foreach (var pair in pairs)
            {
                pair.Halt();
            }
        }

        _log.HostStopped(pairs.Count, _time.GetElapsedTime(startedAt).Milliseconds);
    }

    /// <summary>
    /// Enqueues a command for its pair's loop. The returned task completes with success only after the
    /// command is durable in the log AND applied; it fails for host-level problems (unknown or halted pair,
    /// shutdown). Business outcomes arrive asynchronously as engine events on the sink.
    /// </summary>
    public Task<Result<EngineCommandAck>> SubmitAsync(string pair, EngineCommand command)
    {
        PairState? state = null;
        lock (_gate)
        {
            foreach (var candidate in _pairs)
            {
                if (string.Equals(candidate.Config.Symbol, pair, StringComparison.Ordinal))
                {
                    state = candidate;
                    break;
                }
            }
        }

        if (state is null)
        {
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.PairNotRegistered(pair)));
        }

        if (state.IsHalted)
        {
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.PairHalted(pair)));
        }

        if (_phase != 1)
        {
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.EngineShuttingDown(pair)));
        }

        var envelope = new CommandEnvelope(
            command,
            new TaskCompletionSource<Result<EngineCommandAck>>(TaskCreationOptions.RunContinuationsAsynchronously),
            _time.GetTimestamp()
        );
        // ADX-002: đếm trước khi ghi để số đọc được không bao giờ âm khi loop lấy lệnh quá nhanh.
        state.IncrementQueued();
        if (!state.Channel.Writer.TryWrite(envelope))
        {
            state.DecrementQueued();
            return Task.FromResult(Result.Failure<EngineCommandAck>(TradingErrors.EngineShuttingDown(pair)));
        }

        return envelope.Ack.Task;
    }

    private List<PairConfig> BuildConfigs()
    {
        var configs = new Dictionary<string, PairConfig>(StringComparer.Ordinal);
        foreach (var symbol in _options.Pairs)
        {
            if (_registeredPairs.TryGetValue(symbol, out var registered))
            {
                configs[symbol] = registered;
            }
            else
            {
                configs[symbol] = PairConfig.Create(
                    symbol,
                    _options.DefaultTickSize,
                    _options.DefaultStepSize,
                    _options.DefaultMinNotional
                );
            }
        }

        foreach (var (symbol, config) in _registeredPairs)
        {
            configs.TryAdd(symbol, config);
        }

        return [.. configs.Values];
    }

    private async Task RunPairLoopAsync(PairState state)
    {
        var reader = state.Channel.Reader;
        while (await reader.WaitToReadAsync().ConfigureAwait(false))
        {
            // Drain a batch for group commit: one durable append amortizes the round trip over many commands.
            var batch = new List<CommandEnvelope>(_options.CommandBatchSize);
            batch.Add(await reader.ReadAsync().ConfigureAwait(false));
            state.DecrementQueued();
            while (batch.Count < _options.CommandBatchSize && reader.TryRead(out var more))
            {
                batch.Add(more);
                state.DecrementQueued();
            }

            var firstSequence = state.Engine.Sequence + 1;
            var logged = new LoggedCommand[batch.Count];
            for (var i = 0; i < batch.Count; i++)
            {
                logged[i] = new LoggedCommand(firstSequence + i, batch[i].Command);
            }

            try
            {
                // Write-ahead: the batch is durable BEFORE any command is applied. No cancellation here —
                // during shutdown the queued commands must still be logged, applied and acknowledged.
                await _commandLog
                    .AppendBatchAsync(state.Config.Symbol, logged, CancellationToken.None)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                state.Halt();
                _log.PairHalted(
                    state.Config.Symbol,
                    firstSequence,
                    $"{ex.Message} | inner: {ex.InnerException?.Message ?? "none"}"
                );
                foreach (var envelope in batch)
                {
                    envelope.Ack.TrySetResult(
                        Result.Failure<EngineCommandAck>(
                            TradingErrors.CommandLogAppendFailed(state.Config.Symbol, ex.Message)
                        )
                    );
                }

                FailQueued(state);
                return;
            }

            foreach (var envelope in batch)
            {
                var result = state.Engine.Apply(envelope.Command);
                _events.Writer.TryWrite(
                    new EngineEventEnvelope(state.Config, result.Sequence, envelope.Command.Timestamp, result.Events)
                );
                envelope.Ack.TrySetResult(Result.Success(new EngineCommandAck(state.Config.Symbol, result.Sequence)));
                state.CommandsSinceSnapshot++;
                // ADX-002: đo độ trễ từ lúc xếp hàng tới lúc áp dụng xong (cửa sổ 1 phút).
                state.RecordCommand(_time.GetElapsedTime(envelope.EnqueuedAt).TotalMilliseconds, _time.GetUtcNow());
            }

            MaybeSnapshot(state);
        }

        // Channel completed and fully drained: graceful shutdown — leave a fresh checkpoint behind.
        EnqueueSnapshot(state);
    }

    private void FailQueued(PairState state)
    {
        while (state.Channel.Reader.TryRead(out var pending))
        {
            state.DecrementQueued();
            pending.Ack.TrySetResult(Result.Failure<EngineCommandAck>(TradingErrors.PairHalted(state.Config.Symbol)));
        }
    }

    private void MaybeSnapshot(PairState state)
    {
        var now = _time.GetUtcNow();
        if (
            state.CommandsSinceSnapshot >= _options.SnapshotCommandInterval
            || now - state.LastSnapshotAt >= TimeSpan.FromSeconds(_options.SnapshotMaxAgeSeconds)
        )
        {
            EnqueueSnapshot(state);
        }
    }

    /// <summary>
    /// Serializes the matcher state on the loop thread (state is only mutated there) and hands the blob to
    /// the snapshot writer task — the loop never waits for IO.
    /// </summary>
    private void EnqueueSnapshot(PairState state)
    {
        var json = EngineJson.SerializeSnapshot(state.Engine.CaptureState());
        state.CommandsSinceSnapshot = 0;
        state.LastSnapshotAt = _time.GetUtcNow();
        _snapshotWrites.Writer.TryWrite(new SnapshotWrite(state, state.Engine.Sequence, json));
    }

    private async Task RunEventPumpAsync()
    {
        await foreach (var envelope in _events.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            var batch = EngineEventMapper.ToBatch(
                envelope.Config,
                envelope.Sequence,
                envelope.Timestamp,
                envelope.Events
            );
            try
            {
                await _sink.HandleAsync(batch).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _log.EventSinkFailed(envelope.Config.Symbol, envelope.Sequence, ex);
            }
        }
    }

    private async Task RunSnapshotWriterAsync()
    {
        await foreach (var write in _snapshotWrites.Reader.ReadAllAsync().ConfigureAwait(false))
        {
            try
            {
                await _snapshotStore
                    .SaveAsync(write.State.Config.Symbol, write.Sequence, write.Json, CancellationToken.None)
                    .ConfigureAwait(false);
                write.State.MarkSnapshotSaved(write.Sequence);
                _log.SnapshotSaved(write.State.Config.Symbol, write.Sequence);
            }
            catch (Exception ex)
            {
                _log.SnapshotFailed(write.State.Config.Symbol, write.Sequence, ex);
            }
        }
    }

    private IEnumerable<PairState> RunningPairs() => _pairs;

    private sealed record CommandEnvelope(
        EngineCommand Command,
        TaskCompletionSource<Result<EngineCommandAck>> Ack,
        long EnqueuedAt
    );

    private sealed record EngineEventEnvelope(
        PairConfig Config,
        long Sequence,
        DateTimeOffset Timestamp,
        IReadOnlyList<EngineEvent> Events
    );

    private sealed record SnapshotWrite(PairState State, long Sequence, string Json);

    /// <summary>Mẫu độ trễ (ms) của một lệnh, dùng để tính p50/p99 trong cửa sổ 1 phút.</summary>
    private readonly record struct LatencySample(long AtTicks, double Milliseconds);

    private sealed class PairState
    {
        private const long LatencyWindowTicks = TimeSpan.TicksPerMinute;

        private readonly ConcurrentQueue<LatencySample> _latencies = new();

        private long _lastSnapshotSequence;
        private long _lastCommandAtTicks;
        private int _queuedCommands;

        public required PairConfig Config { get; init; }

        public required MatchingEngine Engine { get; init; }

        public required Channel<CommandEnvelope> Channel { get; init; }

        public Task Loop { get; set; } = Task.CompletedTask;

        public long CommandsSinceSnapshot { get; set; }

        public DateTimeOffset LastSnapshotAt { get; set; }

        private volatile bool _halted;

        public bool IsHalted => _halted;

        public void Halt() => _halted = true;

        /// <summary>Số lệnh đang chờ trong hàng đợi (ADX-002). Không dùng Channel.Reader.Count vì kênh unbounded không hỗ trợ.</summary>
        public int QueuedCommands => Math.Max(0, Volatile.Read(ref _queuedCommands));

        public void IncrementQueued() => Interlocked.Increment(ref _queuedCommands);

        public void DecrementQueued() => Interlocked.Decrement(ref _queuedCommands);

        /// <summary>Ghi nhận một lệnh vừa áp dụng xong và dọn mẫu cũ hơn 1 phút.</summary>
        public void RecordCommand(double latencyMs, DateTimeOffset at)
        {
            var ticks = at.UtcTicks;
            Volatile.Write(ref _lastCommandAtTicks, ticks);
            _latencies.Enqueue(new LatencySample(ticks, latencyMs));
            while (_latencies.TryPeek(out var oldest) && oldest.AtTicks < ticks - LatencyWindowTicks)
            {
                _latencies.TryDequeue(out _);
            }
        }

        /// <summary>Đánh dấu sequence đã được ghi xuống snapshot store thành công.</summary>
        public void MarkSnapshotSaved(long sequence) => Volatile.Write(ref _lastSnapshotSequence, sequence);

        public EnginePairStats ToStats(bool engineEnabled, DateTimeOffset now)
        {
            var nowTicks = now.UtcTicks;
            var samples = _latencies
                .Where(s => s.AtTicks >= nowTicks - LatencyWindowTicks)
                .Select(s => s.Milliseconds)
                .Order()
                .ToArray();
            var lastCommandTicks = Volatile.Read(ref _lastCommandAtTicks);

            return new EnginePairStats(
                Config.Symbol,
                Available: engineEnabled && !_halted,
                Recovering: false,
                LastSequence: Engine.Sequence,
                LastSnapshotSequence: Volatile.Read(ref _lastSnapshotSequence),
                QueueDepth: QueuedCommands,
                CommandLatencyP50Ms: Percentile(samples, 0.50),
                CommandLatencyP99Ms: Percentile(samples, 0.99),
                LastCommandAt: lastCommandTicks == 0 ? null : new DateTimeOffset(lastCommandTicks, TimeSpan.Zero)
            );
        }

        /// <summary>Percentile theo nearest-rank; trả 0 khi chưa có mẫu.</summary>
        private static double Percentile(double[] sorted, double fraction)
        {
            if (sorted.Length == 0)
            {
                return 0;
            }

            var rank = (int)Math.Ceiling(fraction * sorted.Length) - 1;
            return sorted[Math.Clamp(rank, 0, sorted.Length - 1)];
        }
    }
}
