using System.Collections.Concurrent;
using System.Diagnostics.Metrics;

namespace CoinBucket.BuildingBlocks.Infrastructure.Observability;

/// <summary>
/// OBS-002: active SignalR connections per hub. SignalR exposes no built-in meter on .NET 10, so each hub
/// increments/decrements a counter in <see cref="OnConnectedAsync"/> / <see cref="OnDisconnectedAsync"/> and
/// this singleton publishes the current values as an observable gauge tagged by <c>hub</c>.
/// </summary>
public sealed class HubConnectionMetrics : IDisposable
{
    public const string MeterName = "CoinBucket.SignalR";
    public const string ConnectionsInstrument = "coinbucket.signalr.connections";
    public const string HubTag = "hub";

    private readonly Meter _meter;
    private readonly ConcurrentDictionary<string, long> _connections = new(StringComparer.Ordinal);

    public HubConnectionMetrics()
    {
        _meter = new Meter(MeterName);
        _meter.CreateObservableGauge(
            ConnectionsInstrument,
            MeasureConnections,
            description: "Active SignalR connections by hub."
        );
    }

    public void Connected(string hub) => _connections.AddOrUpdate(hub, 1, static (_, count) => count + 1);

    public void Disconnected(string hub) =>
        _connections.AddOrUpdate(hub, 0, static (_, count) => Math.Max(0, count - 1));

    private IEnumerable<Measurement<long>> MeasureConnections() =>
        _connections.Select(pair => new Measurement<long>(
            pair.Value,
            new KeyValuePair<string, object?>(HubTag, pair.Key)
        ));

    public void Dispose() => _meter.Dispose();
}
