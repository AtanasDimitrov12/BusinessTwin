using System.Data.Common;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace BusinessTwin.Api.Infrastructure;

/// <summary>Thresholds from configuration section <c>Monitoring</c>.</summary>
public sealed class MonitoringOptions
{
    /// <summary>A request slower than this is logged as a warning.</summary>
    public int SlowRequestMs { get; set; } = 1000;

    /// <summary>A database command slower than this is logged as a warning.</summary>
    public int SlowQueryMs { get; set; } = 250;
}

/// <summary>
/// Measuring the API. Always on: a <c>Server-Timing</c> header on every response (visible in the browser's network
/// tab), one structured log line per request, warnings for slow requests and slow SQL, and .NET metrics for request
/// and simulation durations. Opt-in: export of traces, metrics and logs over OTLP (for example to Grafana Cloud's free
/// tier) when <c>OTEL_EXPORTER_OTLP_ENDPOINT</c> is set. See docs/monitoring.md.
/// </summary>
public static class Observability
{
    public const string ServiceName = "businesstwin-api";

    /// <summary>App-specific metrics. Exported with the rest when OTLP is configured.</summary>
    public static readonly Meter Meter = new("BusinessTwin.Api");

    public static readonly Histogram<double> SimulationDuration = Meter.CreateHistogram<double>(
        "businesstwin.simulation.duration", unit: "ms", description: "Time the scenario engine takes per run (three cases + baseline)");

    public static IServiceCollection AddAppObservability(this IServiceCollection services, IConfiguration config, ILoggingBuilder logging)
    {
        services.Configure<MonitoringOptions>(config.GetSection("Monitoring"));
        services.AddSingleton<SlowQueryInterceptor>();

        if (string.IsNullOrWhiteSpace(config["OTEL_EXPORTER_OTLP_ENDPOINT"])) return services;

        // The OTLP exporter reads endpoint, headers and protocol from the standard OTEL_* environment variables.
        services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(ServiceName))
            .WithTracing(t => t
                .AddAspNetCoreInstrumentation(o => o.Filter = http => !http.Request.Path.StartsWithSegments("/api/health/live"))
                .AddHttpClientInstrumentation()
                .AddNpgsql()
                .AddOtlpExporter())
            .WithMetrics(m => m
                .AddAspNetCoreInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter(Meter.Name, "Npgsql")
                .AddOtlpExporter());
        logging.AddOpenTelemetry(o =>
        {
            o.IncludeFormattedMessage = true;
            o.AddOtlpExporter();
        });
        return services;
    }

    /// <summary>Times every request: Server-Timing header, a log line, and a warning above the slow threshold.</summary>
    public static IApplicationBuilder UseRequestTiming(this IApplicationBuilder app)
    {
        var options = app.ApplicationServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<MonitoringOptions>>().Value;
        var logger = app.ApplicationServices.GetRequiredService<ILoggerFactory>().CreateLogger("BusinessTwin.Requests");

        return app.Use(async (http, next) =>
        {
            var started = Stopwatch.GetTimestamp();
            http.Response.OnStarting(() =>
            {
                var ms = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
                http.Response.Headers["Server-Timing"] = $"app;dur={ms:0.0}";
                return Task.CompletedTask;
            });

            await next(http);

            var elapsed = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            if (http.Request.Path.StartsWithSegments("/api/health/live")) return; // pinged every few seconds
            var route = (http.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? http.Request.Path.ToString();
            var level = elapsed >= options.SlowRequestMs ? LogLevel.Warning : LogLevel.Information;
            // Route template, not the raw path: ids are not logged, and lines group by endpoint.
            logger.Log(level, "HTTP {Method} {Route} → {StatusCode} in {ElapsedMs:0.0} ms{Slow}",
                http.Request.Method, route, http.Response.StatusCode, elapsed, level == LogLevel.Warning ? " (slow)" : "");
        });
    }

    public static T TimeSimulation<T>(Func<T> run)
    {
        var started = Stopwatch.GetTimestamp();
        try { return run(); }
        finally { SimulationDuration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds); }
    }
}

/// <summary>Logs SQL that takes longer than <see cref="MonitoringOptions.SlowQueryMs"/>, without parameter values.</summary>
public sealed class SlowQueryInterceptor(
    Microsoft.Extensions.Options.IOptions<MonitoringOptions> options,
    ILogger<SlowQueryInterceptor> logger) : DbCommandInterceptor
{
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken ct = default)
    {
        Check(command, eventData.Duration);
        return base.ReaderExecutedAsync(command, eventData, result, ct);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken ct = default)
    {
        Check(command, eventData.Duration);
        return base.NonQueryExecutedAsync(command, eventData, result, ct);
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken ct = default)
    {
        Check(command, eventData.Duration);
        return base.ScalarExecutedAsync(command, eventData, result, ct);
    }

    private void Check(DbCommand command, TimeSpan duration)
    {
        if (duration.TotalMilliseconds < options.Value.SlowQueryMs) return;
        var sql = command.CommandText.Length > 300 ? command.CommandText[..300] + "…" : command.CommandText;
        logger.LogWarning("Slow SQL ({ElapsedMs:0} ms): {Sql}", duration.TotalMilliseconds, sql);
    }
}
