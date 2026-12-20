using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.Dashboard;

public sealed record ActiveIncidentOverviewDto(
    Guid IncidentId,
    Guid MonitorId,
    string MonitorName,
    string ClientName,
    IncidentStatus Status,
    FailureType FailureType,
    string DiagnosticSummary,
    string SuggestedAction,
    DateTime StartedAtUtc);

public sealed record SslWarningDto(
    Guid MonitorId,
    string MonitorName,
    string ClientName,
    DateTime SslExpiresAtUtc,
    int DaysRemaining);

public sealed record ClientHealthOverviewDto(
    Guid ClientId,
    string ClientName,
    int TotalMonitors,
    int UpCount,
    int DegradedCount,
    int DownCount);

public sealed record AgencyOverviewDto(
    int TotalClients,
    int TotalMonitors,
    int MonitorsUp,
    int MonitorsDegraded,
    int MonitorsDown,
    int MonitorsPaused,
    double OverallHealthPercentage,
    List<ActiveIncidentOverviewDto> ActiveIncidents,
    List<SslWarningDto> ExpiringSslCertificates,
    List<ClientHealthOverviewDto> ClientHealth);

public sealed record GetAgencyOverviewQuery : IRequest<Result<AgencyOverviewDto>>;

public sealed class GetAgencyOverviewQueryHandler : IRequestHandler<GetAgencyOverviewQuery, Result<AgencyOverviewDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IMonitorRepository _monitors;
    private readonly IIncidentRepository _incidents;

    public GetAgencyOverviewQueryHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IMonitorRepository monitors,
        IIncidentRepository incidents)
    {
        _currentUser = currentUser;
        _clients = clients;
        _monitors = monitors;
        _incidents = incidents;
    }

    public async Task<Result<AgencyOverviewDto>> Handle(GetAgencyOverviewQuery request, CancellationToken ct)
    {
        var workspaceId = _currentUser.WorkspaceId;

        var clients = await _clients.GetByWorkspaceAsync(workspaceId, includeInactive: false, ct);
        var monitors = await _monitors.GetByWorkspaceAsync(workspaceId, clientId: null, status: null, ct);
        var activeIncidents = await _incidents.GetActiveByWorkspaceAsync(workspaceId, ct);

        var activeMonitors = monitors.Where(m => !m.IsPaused).ToList();
        var upCount = activeMonitors.Count(m => m.CurrentStatus == MonitorStatus.Up);
        var degradedCount = activeMonitors.Count(m => m.CurrentStatus == MonitorStatus.Degraded);
        var downCount = activeMonitors.Count(m => m.CurrentStatus == MonitorStatus.Down);
        var pausedCount = monitors.Count(m => m.IsPaused);

        var healthPercent = activeMonitors.Count == 0
            ? 100.0
            : Math.Round((double)upCount / activeMonitors.Count * 100.0, 2);

        var now = DateTime.UtcNow;
        var sslWarnings = monitors
            .Where(m => m.SslExpiresAtUtc.HasValue && m.SslExpiresAtUtc.Value <= now.AddDays(14))
            .OrderBy(m => m.SslExpiresAtUtc)
            .Select(m => new SslWarningDto(
                m.Id,
                m.Name,
                m.Client?.Name ?? string.Empty,
                m.SslExpiresAtUtc!.Value,
                Math.Max(0, (int)(m.SslExpiresAtUtc.Value - now).TotalDays)))
            .ToList();

        var incidentDtos = activeIncidents.Select(i => new ActiveIncidentOverviewDto(
            i.Id,
            i.MonitorId,
            i.Monitor?.Name ?? string.Empty,
            i.Monitor?.Client?.Name ?? string.Empty,
            i.Status,
            i.FailureType,
            i.DiagnosticSummary,
            i.SuggestedAction,
            i.StartedAtUtc)).ToList();

        var clientHealth = clients.Select(c => new ClientHealthOverviewDto(
            c.Id,
            c.Name,
            c.Monitors.Count,
            c.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Up),
            c.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Degraded),
            c.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Down)))
            .OrderByDescending(c => c.DownCount)
            .ThenBy(c => c.ClientName)
            .ToList();

        return Result.Success(new AgencyOverviewDto(
            clients.Count,
            monitors.Count,
            upCount,
            degradedCount,
            downCount,
            pausedCount,
            healthPercent,
            incidentDtos,
            sslWarnings,
            clientHealth));
    }
}
