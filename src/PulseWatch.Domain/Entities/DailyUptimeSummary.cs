namespace PulseWatch.Domain.Entities;

public sealed class DailyUptimeSummary : BaseEntity
{
    public Guid MonitorId { get; private set; }
    public DateOnly DateUtc { get; private set; }
    public int TotalChecks { get; private set; }
    public int SuccessfulChecks { get; private set; }
    public double AverageResponseTimeMs { get; private set; }
    public int IncidentCount { get; private set; }
    public int TotalDowntimeSeconds { get; private set; }

    public MonitorTarget Monitor { get; private set; } = default!;

    private DailyUptimeSummary() { }

    public DailyUptimeSummary(
        Guid monitorId,
        DateOnly dateUtc,
        int totalChecks,
        int successfulChecks,
        double averageResponseTimeMs,
        int incidentCount,
        int totalDowntimeSeconds)
    {
        MonitorId = monitorId;
        DateUtc = dateUtc;
        UpdateMetrics(totalChecks, successfulChecks, averageResponseTimeMs, incidentCount, totalDowntimeSeconds);
    }

    public void UpdateMetrics(
        int totalChecks,
        int successfulChecks,
        double averageResponseTimeMs,
        int incidentCount,
        int totalDowntimeSeconds)
    {
        TotalChecks = Math.Max(0, totalChecks);
        SuccessfulChecks = Math.Clamp(successfulChecks, 0, TotalChecks);
        AverageResponseTimeMs = Math.Round(Math.Max(0, averageResponseTimeMs), 1);
        IncidentCount = Math.Max(0, incidentCount);
        TotalDowntimeSeconds = Math.Max(0, totalDowntimeSeconds);
        MarkUpdated();
    }

    public double UptimePercentage =>
        TotalChecks == 0 ? 100.0 : Math.Round((double)SuccessfulChecks / TotalChecks * 100.0, 2);
}
