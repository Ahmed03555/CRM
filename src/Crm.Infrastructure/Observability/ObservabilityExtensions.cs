using Crm.Application.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;

namespace Crm.Infrastructure.Observability;

/// <summary>
/// OpenTelemetry for API and Worker: distributed traces (HTTP in/out, SQL, CQRS handlers,
/// outbox), metrics (latency histograms, runtime, slow-request counters) and structured logs.
/// Everything is exported over OTLP (Jaeger / Grafana / Aspire Dashboard / any vendor).
/// </summary>
public static class ObservabilityExtensions
{
    public static IHostApplicationBuilder AddCrmObservability(this IHostApplicationBuilder builder, string serviceName)
    {
        var otlpEndpoint = builder.Configuration["OTEL_EXPORTER_OTLP_ENDPOINT"];
        var useOtlp = !string.IsNullOrWhiteSpace(otlpEndpoint);

        builder.Logging.AddOpenTelemetry(logging =>
        {
            logging.IncludeFormattedMessage = true;
            logging.IncludeScopes = true;
        });

        var otel = builder.Services.AddOpenTelemetry()
            .ConfigureResource(r => r.AddService(serviceName, serviceInstanceId: Environment.MachineName))
            .WithTracing(tracing => tracing
                .AddSource(ApplicationDiagnostics.SourceName, "Crm.Outbox")
                .AddAspNetCoreInstrumentation(o =>
                {
                    // Health probes from the load balancer would drown the real traffic.
                    o.Filter = ctx => !ctx.Request.Path.StartsWithSegments("/health");
                    o.RecordException = true;
                })
                .AddHttpClientInstrumentation(o => o.RecordException = true)
                .AddSqlClientInstrumentation())
            .WithMetrics(metrics => metrics
                .AddMeter(ApplicationDiagnostics.SourceName)
                .AddAspNetCoreInstrumentation()
                .AddHttpClientInstrumentation()
                .AddRuntimeInstrumentation()
                .AddMeter("Microsoft.AspNetCore.Hosting", "Microsoft.AspNetCore.Server.Kestrel", "System.Net.Http", "Microsoft.Data.SqlClient.EventSource"));

        if (useOtlp)
        {
            otel.UseOtlpExporter();
        }

        return builder;
    }
}
