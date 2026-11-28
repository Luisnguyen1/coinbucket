using System.Diagnostics.Metrics;

namespace CoinBucket.Modules.Market.Application.Sync;

/// <summary>
/// OBS-002: ingestion health for the operations dashboard. One singleton instance owns the
/// <c>CoinBucket.Market</c> meter; the sync worker records each cycle and the observable lag gauge reports
/// seconds since the last successful sync, so a stalled ingestion is visible without reading logs.
/// </summary>
public sealed class MarketIngestionMetrics : IDisposable
{
    public const string MeterName = "CoinBucket.Market";
    public const string IngestionLagInstrument = "coinbucket.market.ingestion.lag";
    public const string ProviderErrorsInstrument = "coinbucket.market.provider.errors";
    public const string SyncDurationInstrument = "coinbucket.market.sync.duration";
    public const string CoinsSyncedInstrument = "coinbucket.market.sync.coins";

    private const long NoSuccessfulSync = long.MinValue;

    private readonly Meter _meter;
    private readonly TimeProvider _timeProvider;
    private readonly Counter<long> _providerErrors;
    private readonly Counter<long> _coinsSynced;
    private readonly Histogram<double> _syncDuration;
    private long _lastSuccessUtcTicks = NoSuccessfulSync;

    public MarketIngestionMetrics(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
        _meter = new Meter(MeterName);
        _providerErrors = _meter.CreateCounter<long>(
            ProviderErrorsInstrument,
            description: "Market data provider calls that failed."
        );
        _coinsSynced = _meter.CreateCounter<long>(
            CoinsSyncedInstrument,
            description: "Coin quotes persisted by successful sync cycles."
        );
        _syncDuration = _meter.CreateHistogram<double>(
            SyncDurationInstrument,
            unit: "s",
            description: "Duration of one market data sync cycle."
        );
        _meter.CreateObservableGauge(
            IngestionLagInstrument,
            MeasureIngestionLag,
            unit: "s",
            description: "Seconds since the last successful market data sync."
        );
    }

    public void RecordProviderError() => _providerErrors.Add(1);

    public void RecordSyncSuccess(TimeSpan duration, int coins)
    {
        Interlocked.Exchange(ref _lastSuccessUtcTicks, _timeProvider.GetUtcNow().UtcTicks);
        _syncDuration.Record(duration.TotalSeconds);
        _coinsSynced.Add(coins);
    }

    private IEnumerable<Measurement<double>> MeasureIngestionLag()
    {
        var lastSuccess = Interlocked.Read(ref _lastSuccessUtcTicks);
        if (lastSuccess == NoSuccessfulSync)
        {
            // Nothing has succeeded yet: emit no sample instead of a fake zero that would hide the problem.
            yield break;
        }

        var elapsedTicks = _timeProvider.GetUtcNow().UtcTicks - lastSuccess;
        yield return new Measurement<double>(Math.Max(0, elapsedTicks / (double)TimeSpan.TicksPerSecond));
    }

    public void Dispose() => _meter.Dispose();
}
