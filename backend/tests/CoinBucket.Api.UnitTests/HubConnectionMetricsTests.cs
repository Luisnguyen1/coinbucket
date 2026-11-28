using System.Diagnostics.Metrics;
using CoinBucket.BuildingBlocks.Infrastructure.Observability;
using CoinBucket.Modules.Market.Infrastructure.RealTime;
using CoinBucket.Modules.Notifications.Infrastructure.RealTime;
using Shouldly;

namespace CoinBucket.Api.UnitTests;

/// <summary>OBS-002: active SignalR connections must be reported per hub and never go negative.</summary>
public sealed class HubConnectionMetricsTests
{
    [Fact]
    public void Connections_gauge_reports_active_connections_per_hub()
    {
        using var metrics = new HubConnectionMetrics();
        using var listener = new MetricListener(HubConnectionMetrics.MeterName);

        metrics.Connected(nameof(MarketHub));
        metrics.Connected(nameof(MarketHub));
        metrics.Connected(nameof(NotificationsHub));

        listener.Collect();

        HubValue(listener, nameof(MarketHub)).ShouldBe(2);
        HubValue(listener, nameof(NotificationsHub)).ShouldBe(1);
    }

    [Fact]
    public void Disconnect_never_reports_negative_connections()
    {
        using var metrics = new HubConnectionMetrics();
        using var listener = new MetricListener(HubConnectionMetrics.MeterName);

        metrics.Connected(nameof(NotificationsHub));
        metrics.Disconnected(nameof(NotificationsHub));
        metrics.Disconnected(nameof(NotificationsHub));

        listener.Collect();

        HubValue(listener, nameof(NotificationsHub)).ShouldBe(0);
    }

    private static double HubValue(MetricListener listener, string hub) =>
        listener
            .Measurements.Where(m => m.Name == HubConnectionMetrics.ConnectionsInstrument)
            .Single(m => m.Tags[HubConnectionMetrics.HubTag] as string == hub)
            .Value;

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
                (instrument, value, tags, _) =>
                    Measurements.Add(
                        new Measurement(
                            instrument.Name,
                            value,
                            tags.ToArray().ToDictionary(pair => pair.Key, pair => pair.Value)
                        )
                    )
            );
            _listener.Start();
        }

        public List<Measurement> Measurements { get; } = [];

        public void Collect() => _listener.RecordObservableInstruments();

        public void Dispose() => _listener.Dispose();

        public sealed record Measurement(string Name, double Value, IReadOnlyDictionary<string, object?> Tags);
    }
}
