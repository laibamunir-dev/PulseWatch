using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Application.Features.Analytics;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.ClientPortal;

public sealed record ClientPortalSettingsDto(
    Guid ClientId,
    string ClientName,
    bool IsPortalEnabled,
    string? PortalSlug,
    string? PortalAccessToken,
    string? PortalPath);

public sealed record PortalMonitorDto(
    Guid MonitorId,
    string Name,
    string Url,
    MonitorStatus CurrentStatus,
    double UptimePercentage,
    double AverageResponseTimeMs,
    SslHealthStatus SslHealth,
    DateTime? SslExpiresAtUtc,
    DateTime? LastCheckedAtUtc);

public sealed record PortalIncidentDto(
    Guid IncidentId,
    string MonitorName,
    IncidentStatus Status,
    FailureType FailureType,
    string DiagnosticSummary,
    DateTime StartedAtUtc,
    DateTime? ResolvedAtUtc,
    int DurationSeconds);

public sealed record PortalMaintenanceItemDto(
    Guid Id,
    string Title,
    MaintenanceCategory Category,
    MaintenanceLogStatus Status,
    string Description,
    string? WorkPerformed,
    DateTime PerformedAtUtc,
    DateTime? CompletedAtUtc,
    int? TimeSpentMinutes);

public sealed record ClientPortalOverviewDto(
    string AgencyName,
    string ClientName,
    string? CompanyUrl,
    int PeriodDays,
    StatusPageOverallState OverallState,
    double OverallUptimePercentage,
    int TotalMonitors,
    int MonitorsUp,
    int MonitorsDown,
    DateTime GeneratedAtUtc,
    List<PortalMonitorDto> Monitors,
    List<PortalIncidentDto> RecentIncidents,
    List<PortalMaintenanceItemDto> MaintenanceHistory);

public sealed record GeneratedPdfFileDto(byte[] Content, string FileName);

public sealed record EnableClientPortalCommand(Guid ClientId, string? PreferredSlug = null)
    : IRequest<Result<ClientPortalSettingsDto>>;

public sealed class EnableClientPortalCommandHandler : IRequestHandler<EnableClientPortalCommand, Result<ClientPortalSettingsDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IUnitOfWork _unitOfWork;

    public EnableClientPortalCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ClientPortalSettingsDto>> Handle(EnableClientPortalCommand request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null || !client.IsActive)
        {
            return Result.Failure<ClientPortalSettingsDto>(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        var desiredBase = Client.NormalizePortalSlug(
            !string.IsNullOrWhiteSpace(request.PreferredSlug)
                ? request.PreferredSlug
                : client.PortalSlug ?? client.Name);

        var candidate = desiredBase;
        var suffix = 1;
        while (await _clients.PortalSlugExistsAsync(candidate, excludeClientId: client.Id, ct))
        {
            candidate = $"{desiredBase}-{suffix++}";
        }

        client.EnablePortal(candidate);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(ToSettingsDto(client));
    }

    internal static ClientPortalSettingsDto ToSettingsDto(Client c) => new(
        c.Id,
        c.Name,
        c.IsPortalEnabled,
        c.PortalSlug,
        c.PortalAccessToken,
        c.IsPortalEnabled && !string.IsNullOrWhiteSpace(c.PortalSlug)
            ? $"/api/v1/portal/{c.PortalSlug}?token={c.PortalAccessToken}"
            : null);
}

public sealed record RegenerateClientPortalTokenCommand(Guid ClientId) : IRequest<Result<ClientPortalSettingsDto>>;

public sealed class RegenerateClientPortalTokenCommandHandler
    : IRequestHandler<RegenerateClientPortalTokenCommand, Result<ClientPortalSettingsDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IUnitOfWork _unitOfWork;

    public RegenerateClientPortalTokenCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ClientPortalSettingsDto>> Handle(RegenerateClientPortalTokenCommand request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure<ClientPortalSettingsDto>(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        client.RegeneratePortalToken();
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success(EnableClientPortalCommandHandler.ToSettingsDto(client));
    }
}

public sealed record DisableClientPortalCommand(Guid ClientId) : IRequest<Result>;

public sealed class DisableClientPortalCommandHandler : IRequestHandler<DisableClientPortalCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IUnitOfWork _unitOfWork;

    public DisableClientPortalCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DisableClientPortalCommand request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        client.DisablePortal();
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record GetClientPortalOverviewQuery(string PortalSlug, string? AccessToken, int Days = 30)
    : IRequest<Result<ClientPortalOverviewDto>>;

public sealed class GetClientPortalOverviewQueryHandler
    : IRequestHandler<GetClientPortalOverviewQuery, Result<ClientPortalOverviewDto>>
{
    private readonly IClientRepository _clients;
    private readonly IAnalyticsRepository _analytics;
    private readonly IIncidentRepository _incidents;
    private readonly IMaintenanceLogRepository _maintenanceLogs;

    public GetClientPortalOverviewQueryHandler(
        IClientRepository clients,
        IAnalyticsRepository analytics,
        IIncidentRepository incidents,
        IMaintenanceLogRepository maintenanceLogs)
    {
        _clients = clients;
        _analytics = analytics;
        _incidents = incidents;
        _maintenanceLogs = maintenanceLogs;
    }

    public async Task<Result<ClientPortalOverviewDto>> Handle(GetClientPortalOverviewQuery request, CancellationToken ct)
    {
        var client = await _clients.GetByPortalSlugAsync(request.PortalSlug.Trim().ToLowerInvariant(), ct);
        if (client is null || !client.IsPortalEnabled)
        {
            return Result.Failure<ClientPortalOverviewDto>(Error.NotFound("ClientPortal.NotFound", "Client portal not found."));
        }

        if (!client.CanAccessPortal(request.AccessToken))
        {
            return Result.Failure<ClientPortalOverviewDto>(
                Error.Forbidden("ClientPortal.Forbidden", "Invalid or missing client portal access token."));
        }

        var days = Math.Clamp(request.Days, 1, 90);
        var now = DateTime.UtcNow;
        var endDate = DateOnly.FromDateTime(now);
        var startDate = endDate.AddDays(-(days - 1));

        var monitorDtos = new List<PortalMonitorDto>(client.Monitors.Count);
        foreach (var monitor in client.Monitors.OrderBy(m => m.Name))
        {
            var daily = await _analytics.GetMonitorDailyUptimeAsync(monitor.Id, startDate, endDate, ct);
            var (uptimePct, _, _, avgMs, _, _) = GetMonitorUptimeAnalyticsQueryHandler.Aggregate(daily);

            monitorDtos.Add(new PortalMonitorDto(
                monitor.Id,
                monitor.Name,
                monitor.Url,
                monitor.CurrentStatus,
                uptimePct,
                avgMs,
                monitor.GetSslHealthStatus(now),
                monitor.SslExpiresAtUtc,
                monitor.LastCheckedAtUtc));
        }

        var incidents = await _incidents.GetByWorkspaceAsync(
            client.WorkspaceId,
            status: null,
            monitorId: null,
            clientId: client.Id,
            take: 30,
            ct);

        var incidentDtos = incidents
            .Where(i => i.StartedAtUtc >= now.AddDays(-days))
            .Select(i => new PortalIncidentDto(
                i.Id,
                i.Monitor?.Name ?? string.Empty,
                i.Status,
                i.FailureType,
                i.DiagnosticSummary,
                i.StartedAtUtc,
                i.ResolvedAtUtc,
                i.GetDurationSeconds(now)))
            .ToList();

        var maintenance = await _maintenanceLogs.GetClientVisibleAsync(client.Id, now.AddDays(-days), take: 50, ct);
        var maintenanceDtos = maintenance.Select(m => new PortalMaintenanceItemDto(
            m.Id,
            m.Title,
            m.Category,
            m.Status,
            m.Description,
            m.WorkPerformed,
            m.PerformedAtUtc,
            m.CompletedAtUtc,
            m.TimeSpentMinutes)).ToList();

        var overallUptime = monitorDtos.Count == 0 ? 100.0 : Math.Round(monitorDtos.Average(m => m.UptimePercentage), 2);
        var overallState = StatusPage.ComputeOverallState(client.Monitors.Select(m => m.CurrentStatus));

        return Result.Success(new ClientPortalOverviewDto(
            client.Workspace?.Name ?? "PulseWatch Agency",
            client.Name,
            client.CompanyUrl,
            days,
            overallState,
            overallUptime,
            client.Monitors.Count,
            client.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Up),
            client.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Down),
            now,
            monitorDtos,
            incidentDtos,
            maintenanceDtos));
    }
}

public sealed record GenerateClientPdfReportQuery(Guid ClientId, int Days = 30) : IRequest<Result<GeneratedPdfFileDto>>;

public sealed class GenerateClientPdfReportQueryHandler
    : IRequestHandler<GenerateClientPdfReportQuery, Result<GeneratedPdfFileDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IAnalyticsRepository _analytics;
    private readonly IIncidentRepository _incidents;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IClientPdfReportGenerator _pdfGenerator;

    public GenerateClientPdfReportQueryHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IAnalyticsRepository analytics,
        IIncidentRepository incidents,
        IMaintenanceLogRepository maintenanceLogs,
        IClientPdfReportGenerator pdfGenerator)
    {
        _currentUser = currentUser;
        _clients = clients;
        _analytics = analytics;
        _incidents = incidents;
        _maintenanceLogs = maintenanceLogs;
        _pdfGenerator = pdfGenerator;
    }

    public async Task<Result<GeneratedPdfFileDto>> Handle(GenerateClientPdfReportQuery request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure<GeneratedPdfFileDto>(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        return await BuildPdfAsync(client, request.Days, _analytics, _incidents, _maintenanceLogs, _pdfGenerator, ct);
    }

    internal static async Task<Result<GeneratedPdfFileDto>> BuildPdfAsync(
        Client client,
        int requestedDays,
        IAnalyticsRepository analytics,
        IIncidentRepository incidentsRepo,
        IMaintenanceLogRepository maintenanceRepo,
        IClientPdfReportGenerator pdfGenerator,
        CancellationToken ct)
    {
        var days = Math.Clamp(requestedDays, 1, 90);
        var now = DateTime.UtcNow;
        var endDate = DateOnly.FromDateTime(now);
        var startDate = endDate.AddDays(-(days - 1));

        var monitorRows = new List<ClientPdfMonitorRow>(client.Monitors.Count);
        foreach (var m in client.Monitors.OrderBy(m => m.Name))
        {
            var daily = await analytics.GetMonitorDailyUptimeAsync(m.Id, startDate, endDate, ct);
            var (uptimePct, _, _, avgMs, incCount, downtimeSec) = GetMonitorUptimeAnalyticsQueryHandler.Aggregate(daily);

            monitorRows.Add(new ClientPdfMonitorRow(
                m.Name,
                m.Url,
                m.CurrentStatus.ToString(),
                uptimePct,
                avgMs,
                incCount,
                downtimeSec,
                m.GetSslHealthStatus(now).ToString()));
        }

        var incidents = (await incidentsRepo.GetByWorkspaceAsync(client.WorkspaceId, null, null, client.Id, 50, ct))
            .Where(i => i.StartedAtUtc >= now.AddDays(-days))
            .Select(i => new ClientPdfIncidentRow(
                i.Monitor?.Name ?? string.Empty,
                i.FailureType.ToString(),
                i.Status.ToString(),
                i.StartedAtUtc,
                i.GetDurationSeconds(now),
                i.DiagnosticSummary))
            .ToList();

        var maintenance = (await maintenanceRepo.GetClientVisibleAsync(client.Id, now.AddDays(-days), 50, ct))
            .Select(l => new ClientPdfMaintenanceRow(
                l.PerformedAtUtc,
                l.Category.ToString(),
                l.Title,
                l.Status.ToString(),
                l.WorkPerformed ?? l.Description,
                l.TimeSpentMinutes))
            .ToList();

        var overallUptime = monitorRows.Count == 0 ? 100.0 : Math.Round(monitorRows.Average(r => r.UptimePercentage), 2);
        var avgLatency = monitorRows.Count == 0 ? 0.0 : Math.Round(monitorRows.Average(r => r.AverageResponseTimeMs), 1);

        var reportData = new ClientPdfReportData(
            client.Workspace?.Name ?? "PulseWatch Agency",
            client.Name,
            client.ContactEmail,
            days,
            now,
            overallUptime,
            avgLatency,
            monitorRows.Count,
            monitorRows.Sum(r => r.IncidentCount),
            monitorRows.Sum(r => r.TotalDowntimeSeconds),
            maintenance.Count(m => m.Status == MaintenanceLogStatus.Completed.ToString()),
            monitorRows,
            incidents,
            maintenance);

        var bytes = pdfGenerator.Generate(reportData);
        var safeSlug = Client.NormalizePortalSlug(client.Name);
        var fileName = $"pulsewatch-{safeSlug}-{days}d-report-{now:yyyyMMdd}.pdf";

        return Result.Success(new GeneratedPdfFileDto(bytes, fileName));
    }
}

public sealed record GeneratePortalClientPdfReportQuery(string PortalSlug, string? AccessToken, int Days = 30)
    : IRequest<Result<GeneratedPdfFileDto>>;

public sealed class GeneratePortalClientPdfReportQueryHandler
    : IRequestHandler<GeneratePortalClientPdfReportQuery, Result<GeneratedPdfFileDto>>
{
    private readonly IClientRepository _clients;
    private readonly IAnalyticsRepository _analytics;
    private readonly IIncidentRepository _incidents;
    private readonly IMaintenanceLogRepository _maintenanceLogs;
    private readonly IClientPdfReportGenerator _pdfGenerator;

    public GeneratePortalClientPdfReportQueryHandler(
        IClientRepository clients,
        IAnalyticsRepository analytics,
        IIncidentRepository incidents,
        IMaintenanceLogRepository maintenanceLogs,
        IClientPdfReportGenerator pdfGenerator)
    {
        _clients = clients;
        _analytics = analytics;
        _incidents = incidents;
        _maintenanceLogs = maintenanceLogs;
        _pdfGenerator = pdfGenerator;
    }

    public async Task<Result<GeneratedPdfFileDto>> Handle(GeneratePortalClientPdfReportQuery request, CancellationToken ct)
    {
        var client = await _clients.GetByPortalSlugAsync(request.PortalSlug.Trim().ToLowerInvariant(), ct);
        if (client is null || !client.IsPortalEnabled)
        {
            return Result.Failure<GeneratedPdfFileDto>(Error.NotFound("ClientPortal.NotFound", "Client portal not found."));
        }

        if (!client.CanAccessPortal(request.AccessToken))
        {
            return Result.Failure<GeneratedPdfFileDto>(
                Error.Forbidden("ClientPortal.Forbidden", "Invalid or missing client portal access token."));
        }

        return await GenerateClientPdfReportQueryHandler.BuildPdfAsync(
            client, request.Days, _analytics, _incidents, _maintenanceLogs, _pdfGenerator, ct);
    }
}
