using System.Diagnostics.Metrics;
using CoinBucket.Modules.Market.Application.Sync;
using Shouldly;

namespace CoinBucket.Modules.Market.UnitTests;

/// <summary>OBS-002: the market meter must expose lag, provider errors, sync duration and coin throughput.</summary>
public sealed class MarketIngestionMetricsTests
{
    [Fact]
    public void Sync_success_records_duration_and_coin_count()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        using var metrics = new MarketIngestionMetrics(clock);
        using var listener = new MetricListener(MarketIngestionMetrics.MeterName);

        metrics.RecordSyncSuccess(TimeSpan.FromSeconds(2.5), 42);

        listener.Measurements.ShouldContain(m =>
            m.Name == MarketIngestionMetrics.SyncDurationInstrument && m.Value == 2.5
        );
        listener.Measurements.ShouldContain(m =>
            m.Name == MarketIngestionMetrics.CoinsSyncedInstrument && m.Value == 42
        );
    }

    [Fact]
    public void Provider_errors_are_counted()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        using var metrics = new MarketIngestionMetrics(clock);
        using var listener = new MetricListener(MarketIngestionMetrics.MeterName);

        metrics.RecordProviderError();
        metrics.RecordProviderError();

        listener
            .Measurements.Where(m => m.Name == MarketIngestionMetrics.ProviderErrorsInstrument)
            .Sum(m => m.Value)
            .ShouldBe(2);
    }

    [Fact]
    public void Ingestion_lag_is_absent_until_the_first_success()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        using var metrics = new MarketIngestionMetrics(clock);
        using var listener = new MetricListener(MarketIngestionMetrics.MeterName);

        listener.Collect();

        listener.Measurements.ShouldNotContain(m => m.Name == MarketIngestionMetrics.IngestionLagInstrument);
    }

    [Fact]
    public void Ingestion_lag_grows_after_the_last_success()
    {
        var clock = new MutableTimeProvider(DateTimeOffset.UnixEpoch);
        using var metrics = new MarketIngestionMetrics(clock);
        using var listener = new MetricListener(MarketIngestionMetrics.MeterName);

        metrics.RecordSyncSuccess(TimeSpan.FromSeconds(1), 10);
        clock.Now = clock.Now.AddSeconds(90);

        listener.Collect();

        listener
            .Measurements.Where(m => m.Name == MarketIngestionMetrics.IngestionLagInstrument)
            .ShouldHaveSingleItem()
            .Value.ShouldBe(90, tolerance: 0.001);
    }

    private sealed class MutableTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class MetricListener : IDisposable
    {
        private readonly MeterListener _listener = new();

        public MetricListener(string meterName)
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == meterName)
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>(
                (instrument, value, _, _) => Measurements.Add(new Measurement(instrument.Name, value))
            );
            _listener.SetMeasurementEventCallback<double>(
                (instrument, value, _, _) => Measurements.Add(new Measurement(instrument.Name, value))
            );
            _listener.Start();
        }

        public List<Measurement> Measurements { get; } = [];

        public void Collect() => _listener.RecordObservableInstruments();

        public void Dispose() => _listener.Dispose();

        public sealed record Measurement(string Name, double Value);
    }
}
