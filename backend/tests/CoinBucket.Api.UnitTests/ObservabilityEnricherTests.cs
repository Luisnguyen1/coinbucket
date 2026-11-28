using System.Diagnostics;
using CoinBucket.Api.Extensions;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace CoinBucket.Api.UnitTests;

/// <summary>
/// OBS-001: every log event must carry the current W3C trace id, and sensitive values must never reach a sink.
/// </summary>
public sealed class ObservabilityEnricherTests
{
    private static readonly ILogEventPropertyFactory Factory = new TestPropertyFactory();

    [Fact]
    public void Trace_enricher_adds_w3c_trace_and_span_ids()
    {
        Activity.DefaultIdFormat = ActivityIdFormat.W3C;
        using var activity = new Activity("request").Start();

        var logEvent = NewLogEvent();
        new TraceContextEnricher().Enrich(logEvent, Factory);

        Scalar(logEvent, "TraceId").ShouldBe(activity.TraceId.ToHexString());
        Scalar(logEvent, "SpanId").ShouldBe(activity.SpanId.ToHexString());
    }

    [Fact]
    public void Trace_enricher_leaves_events_without_an_activity_untouched()
    {
        Activity.Current = null;
        var logEvent = NewLogEvent();

        new TraceContextEnricher().Enrich(logEvent, Factory);

        logEvent.Properties.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("Email", "alice@example.com", "a***@example.com")]
    [InlineData("Contact", "write to alice@example.com now", "write to a***@example.com now")]
    [InlineData("Password", "hunter2", "[redacted]")]
    [InlineData("access_token", "opaque", "[redacted]")]
    [InlineData("ApiKey", "opaque", "[redacted]")]
    [InlineData("Authorization", "Bearer opaque", "[redacted]")]
    public void Masking_enricher_hides_emails_and_secret_values(string propertyName, string value, string expected)
    {
        var logEvent = NewLogEvent();
        logEvent.AddPropertyIfAbsent(new LogEventProperty(propertyName, new ScalarValue(value)));

        new SensitiveDataMaskingEnricher().Enrich(logEvent, Factory);

        Scalar(logEvent, propertyName).ShouldBe(expected);
    }

    [Fact]
    public void Masking_enricher_keeps_ordinary_values()
    {
        var logEvent = NewLogEvent();
        logEvent.AddPropertyIfAbsent(new LogEventProperty("Pair", new ScalarValue("BTCUSDT")));

        new SensitiveDataMaskingEnricher().Enrich(logEvent, Factory);

        Scalar(logEvent, "Pair").ShouldBe("BTCUSDT");
    }

    private static string Scalar(LogEvent logEvent, string name) =>
        logEvent.Properties[name].ShouldBeOfType<ScalarValue>().Value.ShouldBeOfType<string>();

    private static LogEvent NewLogEvent() =>
        new(
            DateTimeOffset.UnixEpoch,
            LogEventLevel.Information,
            exception: null,
            MessageTemplate.Empty,
            properties: []
        );

    private sealed class TestPropertyFactory : ILogEventPropertyFactory
    {
        public LogEventProperty CreateProperty(string name, object? value, bool destructureObjects = false) =>
            new(name, new ScalarValue(value));
    }
}
