using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace PulseWatch.Application.Common.Observability;

public static class PulseWatchTelemetry
{
    public const string ServiceName = "PulseWatch";
    public const string ActivitySourceName = "PulseWatch.Monitoring";
    public const string MeterName = "PulseWatch.Metrics";

    public static readonly ActivitySource ActivitySource = new(ActivitySourceName, "1.0.0");
    public static readonly Meter Meter = new(MeterName, "1.0.0");

    public static readonly Counter<long> ChecksExecuted =
        Meter.CreateCounter<long>("pulsewatch.checks.executed", description: "Total monitor HTTP checks executed.");

    public static readonly Histogram<double> CheckDurationMs =
        Meter.CreateHistogram<double>("pulsewatch.checks.duration.ms", unit: "ms", description: "Monitor HTTP check latency.");

    public static readonly Counter<long> IncidentsOpened =
        Meter.CreateCounter<long>("pulsewatch.incidents.opened", description: "Total confirmed incidents opened.");

    public static readonly Counter<long> IncidentsResolved =
        Meter.CreateCounter<long>("pulsewatch.incidents.resolved", description: "Total incidents resolved.");
}
