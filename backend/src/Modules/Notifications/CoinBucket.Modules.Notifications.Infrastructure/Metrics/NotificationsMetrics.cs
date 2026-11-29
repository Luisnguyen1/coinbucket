using System.Diagnostics.Metrics;

namespace CoinBucket.Modules.Notifications.Infrastructure.Metrics;

internal static class NotificationsMetrics
{
    internal const string MeterName = "CoinBucket.Notifications";

    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Sent = Meter.CreateCounter<long>("coinbucket.notifications.email.sent");
    private static readonly Counter<long> Failed = Meter.CreateCounter<long>("coinbucket.notifications.email.failed");
    private static readonly Counter<long> Retried = Meter.CreateCounter<long>("coinbucket.notifications.email.retried");

    private static readonly Histogram<double> DeliveryLatency = Meter.CreateHistogram<double>(
        "coinbucket.notifications.email.delivery_latency",
        unit: "ms"
    );

    public static void RecordSent(TimeSpan latency)
    {
        Sent.Add(1);
        DeliveryLatency.Record(latency.TotalMilliseconds);
    }

    public static void RecordRetry() => Retried.Add(1);

    public static void RecordFailed() => Failed.Add(1);
}
