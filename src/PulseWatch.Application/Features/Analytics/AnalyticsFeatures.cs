using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;

namespace PulseWatch.Application.Features.Analytics;

public sealed record MonitorUptimeAnalyticsDto(
    Guid MonitorId,
    string MonitorName,
    string Url,
    int PeriodDays,
    double UptimePercentage,
    int TotalChecks,
    int FailedChecks,
    double AverageResponseTimeMs,
    int TotalIncidents,
    int TotalDowntimeSeconds,
    List<DailyUptimePoint> DailyBreakdown);

public sealed record ClientMonitorReliabilityRowDto(
    Guid MonitorId,
    string MonitorName,
    string Url,
    double UptimePercentage,
    double AverageResponseTimeMs,
    int TotalIncidents,
    int TotalDowntimeSeconds);

public sealed record ClientUptimeReportDto(
    Guid ClientId,
    string ClientName,
    int PeriodDays,
    double AverageUptimePercentage,
    double AverageResponseTimeMs,
    int TotalIncidents,
    int TotalDowntimeSeconds,
    DateTime GeneratedAtUtc,
    List<ClientMonitorReliabilityRowDto> Monitors);

public sealed record GetMonitorUptimeAnalyticsQuery(Guid MonitorId, int Days = 30) : IRequest<Result<MonitorUptimeAnalyticsDto>>;

public sealed class GetMonitorUptimeAnalyticsQueryHandler
    : IRequestHandler<GetMonitorUptimeAnalyticsQuery, Result<MonitorUptimeAnalyticsDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IAnalyticsRepository _analytics;

    public GetMonitorUptimeAnalyticsQueryHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IAnalyticsRepository analytics)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _analytics = analytics;
    }

    public async Task<Result<MonitorUptimeAnalyticsDto>> Handle(GetMonitorUptimeAnalyticsQuery request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure<MonitorUptimeAnalyticsDto>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        var days = Math.Clamp(request.Days, 1, 90);
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = endDate.AddDays(-(days - 1));

        var daily = await _analytics.GetMonitorDailyUptimeAsync(monitor.Id, startDate, endDate, ct);
        var (uptimePct, totalChecks, failedChecks, avgMs, totalIncidents, totalDowntime) = Aggregate(daily);

        return Result.Success(new MonitorUptimeAnalyticsDto(
            monitor.Id,
            monitor.Name,
            monitor.Url,
            days,
            uptimePct,
            totalChecks,
            failedChecks,
            avgMs,
            totalIncidents,
            totalDowntime,
            daily));
    }

    public static (double UptimePct, int TotalChecks, int FailedChecks, double AvgMs, int Incidents, int DowntimeSec)
        Aggregate(List<DailyUptimePoint> daily)
    {
        var totalChecks = daily.Sum(d => d.TotalChecks);
        var successChecks = daily.Sum(d => d.SuccessfulChecks);
        var failedChecks = totalChecks - successChecks;
        var uptimePct = totalChecks == 0 ? 100.0 : Math.Round((double)successChecks / totalChecks * 100.0, 2);

        var daysWithChecks = daily.Where(d => d.TotalChecks > 0).ToList();
        var avgMs = daysWithChecks.Count == 0
            ? 0.0
            : Math.Round(daysWithChecks.Sum(d => d.AverageResponseTimeMs * d.TotalChecks) / totalChecks, 1);

        var totalIncidents = daily.Sum(d => d.IncidentCount);
        var totalDowntime = daily.Sum(d => d.TotalDowntimeSeconds);

        return (uptimePct, totalChecks, failedChecks, avgMs, totalIncidents, totalDowntime);
    }
}

public sealed record GetClientUptimeReportQuery(Guid ClientId, int Days = 30) : IRequest<Result<ClientUptimeReportDto>>;

public sealed class GetClientUptimeReportQueryHandler
    : IRequestHandler<GetClientUptimeReportQuery, Result<ClientUptimeReportDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IAnalyticsRepository _analytics;

    public GetClientUptimeReportQueryHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IAnalyticsRepository analytics)
    {
        _currentUser = currentUser;
        _clients = clients;
        _analytics = analytics;
    }

    public async Task<Result<ClientUptimeReportDto>> Handle(GetClientUptimeReportQuery request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure<ClientUptimeReportDto>(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        var days = Math.Clamp(request.Days, 1, 90);
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = endDate.AddDays(-(days - 1));

        var rows = new List<ClientMonitorReliabilityRowDto>(client.Monitors.Count);
        foreach (var monitor in client.Monitors.OrderBy(m => m.Name))
        {
            var daily = await _analytics.GetMonitorDailyUptimeAsync(monitor.Id, startDate, endDate, ct);
            var (uptimePct, _, _, avgMs, incidents, downtimeSec) = GetMonitorUptimeAnalyticsQueryHandler.Aggregate(daily);

            rows.Add(new ClientMonitorReliabilityRowDto(
                monitor.Id,
                monitor.Name,
                monitor.Url,
                uptimePct,
                avgMs,
                incidents,
                downtimeSec));
        }

        var overallUptime = rows.Count == 0 ? 100.0 : Math.Round(rows.Average(r => r.UptimePercentage), 2);
        var overallAvgMs = rows.Count == 0 ? 0.0 : Math.Round(rows.Average(r => r.AverageResponseTimeMs), 1);

        return Result.Success(new ClientUptimeReportDto(
            client.Id,
            client.Name,
            days,
            overallUptime,
            overallAvgMs,
            rows.Sum(r => r.TotalIncidents),
            rows.Sum(r => r.TotalDowntimeSeconds),
            DateTime.UtcNow,
            rows));
    }
}
