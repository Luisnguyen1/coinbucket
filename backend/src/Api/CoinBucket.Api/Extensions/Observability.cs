using System.Diagnostics;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Instrumentation.StackExchangeRedis;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;
using StackExchange.Redis;

namespace CoinBucket.Api.Extensions;

public static class Observability
{
    private const string ServiceName = "coinbucket-api";

    /// <summary>
    /// Structured logs (Serilog) plus traces and metrics (OpenTelemetry), correlated by W3C trace ids. Everything
    /// is exported over OTLP when an endpoint is configured; locally that defaults to the Aspire Dashboard from
    /// docker-compose (http://localhost:4317).
    /// </summary>
    /// <remarks>
    /// Request logging: Program.cs uses UseSerilogRequestLogging, which emits exactly one completion log per
    /// request carrying the trace id via <see cref="TraceContextEnricher"/>. The ASP.NET Core instrumentation
    /// below only creates spans (Microsoft.* log categories are raised to Warning in appsettings), so requests
    /// are neither logged twice nor missing a trace id.
    /// </remarks>
    public static WebApplicationBuilder AddObservability(this WebApplicationBuilder builder)
    {
        // W3C is the .NET default; set explicitly so the trace-id/log correlation guarantee does not depend on it.
        Activity.DefaultIdFormat = ActivityIdFormat.W3C;

        var otlpEndpoint = ResolveOtlpEndpoint(builder);

        builder.Services.AddSerilog(
            (services, logger) =>
            {
                logger
                    .ReadFrom.Configuration(builder.Configuration)
                    .ReadFrom.Services(services)
                    .Enrich.FromLogContext()
                    .Enrich.With<TraceContextEnricher>()
                    .Enrich.With<SensitiveDataMaskingEnricher>()
                    .WriteTo.Console(
                        outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] [{TraceId}] {Message:lj}{NewLine}{Exception}"
                    );

                if (otlpEndpoint is not null)
                {
                    logger.WriteTo.OpenTelemetry(options =>
                    {
                        options.Endpoint = otlpEndpoint;
                        options.Protocol = OtlpProtocol.Grpc;
                        options.ResourceAttributes = new Dictionary<string, object> { ["service.name"] = ServiceName };
                    });
                }
            }
        );

        var otel = builder
            .Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddService(ServiceName))
            .WithTracing(tracing =>
                tracing
                    // Spans for every command sent through the shared multiplexer (registered in ApiDefaults).
                    .AddRedisInstrumentation()
                    .AddAspNetCoreInstrumentation(options =>
                    {
                        options.Filter = http => !http.Request.Path.StartsWithSegments("/health");
                        // SignalR hub invocations become spans on .NET 9+; pin it so a package default change cannot
                        // silently drop realtime coverage from the dashboard.
                        options.EnableAspNetCoreSignalRSupport = true;
                    })
                    .AddHttpClientInstrumentation()
                    .AddNpgsql()
                    .AddSource("CoinBucket.Email")
            )
            .WithMetrics(metrics =>
                metrics.AddAspNetCoreInstrumentation().AddHttpClientInstrumentation().AddRuntimeInstrumentation()
            );

        if (otlpEndpoint is not null)
        {
            otel.UseOtlpExporter(OtlpExportProtocol.Grpc, new Uri(otlpEndpoint));
        }

        return builder;
    }

    /// <summary>OTLP endpoint from configuration; Development falls back to the local Aspire Dashboard.</summary>
    private static string? ResolveOtlpEndpoint(WebApplicationBuilder builder) =>
        !string.IsNullOrWhiteSpace(builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"])
            ? builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"]
        : builder.Environment.IsDevelopment() ? "http://localhost:4317"
        : null;
}

/// <summary>
/// Carries the current activity's W3C trace/span ids into every log event, so logs correlate with spans in the
/// Aspire Dashboard. Enrichers run on the logging thread where <see cref="Activity.Current"/> still flows, which
/// covers request logs, module logs and background workers alike.
/// </summary>
internal sealed class TraceContextEnricher : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (Activity.Current is not { } activity)
        {
            return;
        }

        logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("TraceId", activity.TraceId.ToHexString()));
        logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty("SpanId", activity.SpanId.ToHexString()));
    }
}

/// <summary>
/// Masks email-like values in captured log properties and redacts values whose property name suggests a secret.
/// Runs before sinks render, so both structured output and the console message show the masked form.
/// </summary>
internal sealed partial class SensitiveDataMaskingEnricher : ILogEventEnricher
{
    private const string Redacted = "[redacted]";

    private static readonly string[] SecretNameFragments =
    [
        "password",
        "token",
        "secret",
        "apikey",
        "api_key",
        "authorization",
        "cookie",
        "signature",
    ];

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        // Snapshot the names: AddOrUpdateProperty mutates the dictionary being iterated otherwise.
        foreach (var name in logEvent.Properties.Keys.ToList())
        {
            if (logEvent.Properties[name] is not ScalarValue { Value: string value })
            {
                continue;
            }

            if (IsSecretName(name))
            {
                logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(name, Redacted));
            }
            else if (EmailRegex().IsMatch(value))
            {
                var masked = EmailRegex().Replace(value, MaskEmail);
                logEvent.AddOrUpdateProperty(propertyFactory.CreateProperty(name, masked));
            }
        }
    }

    private static bool IsSecretName(string propertyName)
    {
        var lowered = propertyName.ToLowerInvariant();
        return SecretNameFragments.Any(lowered.Contains);
    }

    private static string MaskEmail(Match match)
    {
        var email = match.Value;
        var at = email.IndexOf('@');
        return $"{email[0]}***{email[at..]}";
    }

    [GeneratedRegex(@"[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();
}
