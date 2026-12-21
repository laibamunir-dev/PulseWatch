using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Application.Common.Diagnostics;
using PulseWatch.Application.Features.Analytics;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.Intelligence;

public sealed record MonitorSlaStatusDto(
    Guid MonitorId,
    string MonitorName,
    string ClientName,
    double TargetSlaPercent,
    double ActualUptimePercent,
    int AllowedDowntimeSeconds,
    int ConsumedDowntimeSeconds,
    int RemainingErrorBudgetSeconds,
    bool IsCompliant);

public sealed record WorkspaceSlaOverviewDto(
    int PeriodDays,
    int TotalMonitors,
    int CompliantCount,
    int BreachedCount,
    List<MonitorSlaStatusDto> Monitors);

public sealed record MaintenanceRecommendationDto(
    Guid MonitorId,
    string MonitorName,
    string ClientName,
    RecommendationSeverity Severity,
    string Category,
    string Title,
    string Evidence,
    string RecommendedAction);

public sealed record UpdateMonitorSlaTargetCommand(Guid MonitorId, double SlaTargetPercent) : IRequest<Result<double>>;

public sealed class UpdateMonitorSlaTargetCommandValidator : AbstractValidator<UpdateMonitorSlaTargetCommand>
{
    public UpdateMonitorSlaTargetCommandValidator()
    {
        RuleFor(x => x.MonitorId).NotEmpty();
        RuleFor(x => x.SlaTargetPercent).InclusiveBetween(90.0, 100.0);
    }
}

public sealed class UpdateMonitorSlaTargetCommandHandler : IRequestHandler<UpdateMonitorSlaTargetCommand, Result<double>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMonitorSlaTargetCommandHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<double>> Handle(UpdateMonitorSlaTargetCommand request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure<double>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        monitor.SetSlaTarget(request.SlaTargetPercent);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success(monitor.SlaTargetPercent);
    }
}

public sealed record GetSlaComplianceQuery(int Days = 30) : IRequest<Result<WorkspaceSlaOverviewDto>>;

public sealed class GetSlaComplianceQueryHandler : IRequestHandler<GetSlaComplianceQuery, Result<WorkspaceSlaOverviewDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IAnalyticsRepository _analytics;

    public GetSlaComplianceQueryHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IAnalyticsRepository analytics)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _analytics = analytics;
    }

    public async Task<Result<WorkspaceSlaOverviewDto>> Handle(GetSlaComplianceQuery request, CancellationToken ct)
    {
        var days = Math.Clamp(request.Days, 1, 90);
        var endDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var startDate = endDate.AddDays(-(days - 1));

        var monitors = await _monitors.GetByWorkspaceAsync(_currentUser.WorkspaceId, null, null, ct);
        var results = new List<MonitorSlaStatusDto>(monitors.Count);

        foreach (var monitor in monitors)
        {
            var daily = await _analytics.GetMonitorDailyUptimeAsync(monitor.Id, startDate, endDate, ct);
            var (uptimePct, _, _, _, _, downtimeSec) = GetMonitorUptimeAnalyticsQueryHandler.Aggregate(daily);
            var sla = SlaCalculator.Evaluate(monitor.SlaTargetPercent, uptimePct, days, downtimeSec);

            results.Add(new MonitorSlaStatusDto(
                monitor.Id,
                monitor.Name,
                monitor.Client?.Name ?? string.Empty,
                sla.TargetPercent,
                sla.ActualUptimePercent,
                sla.AllowedDowntimeSeconds,
                sla.ConsumedDowntimeSeconds,
                sla.RemainingErrorBudgetSeconds,
                sla.IsCompliant));
        }

        var ordered = results.OrderBy(r => r.IsCompliant).ThenBy(r => r.ActualUptimePercent).ToList();

        return Result.Success(new WorkspaceSlaOverviewDto(
            days,
            ordered.Count,
            ordered.Count(r => r.IsCompliant),
            ordered.Count(r => !r.IsCompliant),
            ordered));
    }
}

public sealed record GetMaintenanceRecommendationsQuery(int Days = 30)
    : IRequest<Result<List<MaintenanceRecommendationDto>>>;

public sealed class GetMaintenanceRecommendationsQueryHandler
    : IRequestHandler<GetMaintenanceRecommendationsQuery, Result<List<MaintenanceRecommendationDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IAnalyticsRepository _analytics;
    private readonly IIncidentRepository _incidents;

    public GetMaintenanceRecommendationsQueryHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IAnalyticsRepository analytics,
        IIncidentRepository incidents)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _analytics = analytics;
        _incidents = incidents;
    }

    public async Task<Result<List<MaintenanceRecommendationDto>>> Handle(
        GetMaintenanceRecommendationsQuery request,
        CancellationToken ct)
    {
        var days = Math.Clamp(request.Days, 7, 90);
        var now = DateTime.UtcNow;
        var endDate = DateOnly.FromDateTime(now);
        var startDate = endDate.AddDays(-(days - 1));

        var monitors = await _monitors.GetByWorkspaceAsync(_currentUser.WorkspaceId, null, null, ct);
        var recentIncidents = (await _incidents.GetByWorkspaceAsync(_currentUser.WorkspaceId, null, null, null, 200, ct))
            .Where(i => i.StartedAtUtc >= now.AddDays(-days))
            .ToList();

        var recommendations = new List<MaintenanceRecommendationDto>();

        foreach (var monitor in monitors)
        {
            var clientName = monitor.Client?.Name ?? string.Empty;
            var daily = await _analytics.GetMonitorDailyUptimeAsync(monitor.Id, startDate, endDate, ct);
            var (uptimePct, _, _, avgMs, incCount, downtimeSec) = GetMonitorUptimeAnalyticsQueryHandler.Aggregate(daily);

            var sslHealth = monitor.GetSslHealthStatus(now);
            if (sslHealth is SslHealthStatus.Expired or SslHealthStatus.Invalid or SslHealthStatus.Critical)
            {
                recommendations.Add(new MaintenanceRecommendationDto(
                    monitor.Id,
                    monitor.Name,
                    clientName,
                    RecommendationSeverity.Critical,
                    "SslRenewal",
                    "Renew or fix TLS/SSL certificate immediately",
                    monitor.SslError ?? $"SSL health is {sslHealth} (expires {monitor.SslExpiresAtUtc:yyyy-MM-dd}).",
                    "Verify Certbot/Cloudflare auto-renewal and schedule an SSL Renewal maintenance task."));
            }

            if (incCount >= 3)
            {
                recommendations.Add(new MaintenanceRecommendationDto(
                    monitor.Id,
                    monitor.Name,
                    clientName,
                    RecommendationSeverity.Warning,
                    "Infrastructure",
                    "Investigate recurring service instability",
                    $"{incCount} confirmed outages totaling {downtimeSec / 60} min of downtime in the last {days} days.",
                    "Review server resource limits, connection pools, and recurring failure diagnostics."));
            }

            var deployCorrelated = recentIncidents.Count(i => i.MonitorId == monitor.Id && i.CorrelatedDeploymentId.HasValue);
            if (deployCorrelated >= 1)
            {
                recommendations.Add(new MaintenanceRecommendationDto(
                    monitor.Id,
                    monitor.Name,
                    clientName,
                    RecommendationSeverity.Warning,
                    "BugFix",
                    "Harden CI/CD deployment verification",
                    $"{deployCorrelated} outage(s) correlated shortly after GitHub deployments in the last {days} days.",
                    "Add automated pre-deploy smoke tests, health-check rollouts, and staging verification."));
            }

            var sla = SlaCalculator.Evaluate(monitor.SlaTargetPercent, uptimePct, days, downtimeSec);
            if (!sla.IsCompliant)
            {
                recommendations.Add(new MaintenanceRecommendationDto(
                    monitor.Id,
                    monitor.Name,
                    clientName,
                    RecommendationSeverity.Critical,
                    "Infrastructure",
                    $"SLA breach ({actualFormat(uptimePct)}% vs {monitor.SlaTargetPercent:F2}% target)",
                    $"Error budget exhausted ({sla.ConsumedDowntimeSeconds}s consumed vs {sla.AllowedDowntimeSeconds}s allowed).",
                    "Plan a reliability review with the client and log corrective maintenance actions."));
            }

            if (avgMs > 1500)
            {
                recommendations.Add(new MaintenanceRecommendationDto(
                    monitor.Id,
                    monitor.Name,
                    clientName,
                    RecommendationSeverity.Info,
                    "PerformanceTuning",
                    "Optimize slow endpoint response times",
                    $"Average response time is {avgMs:F0} ms over the last {days} days.",
                    "Profile slow database queries, enable Redis/CDN caching, and inspect cold starts."));
            }
        }

        return Result.Success(recommendations
            .OrderByDescending(r => r.Severity)
            .ThenBy(r => r.ClientName)
            .ToList());
    }

    private static string actualFormat(double val) => val.ToString("F2");
}
