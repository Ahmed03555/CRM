using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Crm.Application.Common;

/// <summary>
/// OpenTelemetry sources for the application layer. Every command/query becomes a
/// trace span and a histogram measurement, so slow use cases are visible in the
/// dashboard (Aspire / Jaeger / Grafana) without adding code to each handler.
/// </summary>
public static class ApplicationDiagnostics
{
    public const string SourceName = "Crm.Application";

    public static readonly ActivitySource ActivitySource = new(SourceName);

    private static readonly Meter Meter = new(SourceName);

    public static readonly Histogram<double> RequestDuration =
        Meter.CreateHistogram<double>("crm.request.duration", unit: "ms", description: "Duration of CQRS requests");

    public static readonly Counter<long> SlowRequests =
        Meter.CreateCounter<long>("crm.request.slow", description: "Requests slower than the configured threshold");

    public static readonly Counter<long> FailedRequests =
        Meter.CreateCounter<long>("crm.request.failed", description: "Requests that returned a failure result");
}
