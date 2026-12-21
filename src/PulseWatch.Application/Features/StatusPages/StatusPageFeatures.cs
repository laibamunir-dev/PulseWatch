using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Application.Features.StatusPages;

public sealed record StatusPageSummaryDto(
    Guid Id,
    Guid? ClientId,
    string? ClientName,
    string Title,
    string Slug,
    string? Description,
    string? LogoUrl,
    string BrandColorHex,
    string? CustomDomain,
    bool IsPublic,
    string? AccessToken,
    bool IsEnabled,
    int MonitorCount,
    DateTime CreatedAtUtc);

public sealed record PublicStatusMonitorDto(
    Guid MonitorId,
    string Name,
    MonitorStatus CurrentStatus,
    double Uptime30DaysPercent,
    DateTime? LastCheckedAtUtc,
    List<DailyUptimePoint> DailyHistory);

public sealed record PublicStatusIncidentDto(
    Guid IncidentId,
    string MonitorName,
    IncidentStatus Status,
    string DiagnosticSummary,
    DateTime StartedAtUtc,
    DateTime? ResolvedAtUtc);

public sealed record PublicStatusMaintenanceDto(
    string Title,
    string? Description,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    bool IsCurrentlyActive);

public sealed record PublicStatusPageDto(
    string Title,
    string Slug,
    string? Description,
    string? LogoUrl,
    string BrandColorHex,
    StatusPageOverallState OverallState,
    DateTime GeneratedAtUtc,
    List<PublicStatusMonitorDto> Monitors,
    List<PublicStatusIncidentDto> ActiveIncidents,
    List<PublicStatusMaintenanceDto> ScheduledMaintenance);

public sealed record GetStatusPagesQuery : IRequest<Result<List<StatusPageSummaryDto>>>;

public sealed class GetStatusPagesQueryHandler : IRequestHandler<GetStatusPagesQuery, Result<List<StatusPageSummaryDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IStatusPageRepository _pages;

    public GetStatusPagesQueryHandler(ICurrentUserService currentUser, IStatusPageRepository pages)
    {
        _currentUser = currentUser;
        _pages = pages;
    }

    public async Task<Result<List<StatusPageSummaryDto>>> Handle(GetStatusPagesQuery request, CancellationToken ct)
    {
        var pages = await _pages.GetByWorkspaceAsync(_currentUser.WorkspaceId, ct);
        return Result.Success(pages.Select(ToSummaryDto).ToList());
    }

    internal static StatusPageSummaryDto ToSummaryDto(StatusPage p) => new(
        p.Id,
        p.ClientId,
        p.Client?.Name,
        p.Title,
        p.Slug,
        p.Description,
        p.LogoUrl,
        p.BrandColorHex,
        p.CustomDomain,
        p.IsPublic,
        p.AccessToken,
        p.IsEnabled,
        p.Monitors.Count,
        p.CreatedAtUtc);
}

public sealed record CreateStatusPageCommand(
    string Title,
    string Slug,
    Guid? ClientId = null,
    string? Description = null,
    string? LogoUrl = null,
    string? BrandColorHex = "#2563EB",
    string? CustomDomain = null,
    bool IsPublic = true) : IRequest<Result<StatusPageSummaryDto>>;

public sealed class CreateStatusPageCommandValidator : AbstractValidator<CreateStatusPageCommand>
{
    public CreateStatusPageCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.Slug).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Description).MaximumLength(500);
        RuleFor(x => x.LogoUrl)
            .Must(u => string.IsNullOrWhiteSpace(u) || Uri.TryCreate(u, UriKind.Absolute, out _))
            .WithMessage("LogoUrl must be a valid absolute URL.")
            .MaximumLength(500);
        RuleFor(x => x.BrandColorHex)
            .Matches("^#[0-9A-Fa-f]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.BrandColorHex))
            .WithMessage("BrandColorHex must be a valid 6-digit hex color like #2563EB.");
        RuleFor(x => x.CustomDomain).MaximumLength(255);
    }
}

public sealed class CreateStatusPageCommandHandler : IRequestHandler<CreateStatusPageCommand, Result<StatusPageSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IClientRepository _clients;
    private readonly IStatusPageRepository _pages;
    private readonly IUnitOfWork _unitOfWork;

    public CreateStatusPageCommandHandler(
        ICurrentUserService currentUser,
        IWorkspaceRepository workspaces,
        IClientRepository clients,
        IStatusPageRepository pages,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
        _clients = clients;
        _pages = pages;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<StatusPageSummaryDto>> Handle(CreateStatusPageCommand request, CancellationToken ct)
    {
        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is not null)
        {
            var limits = PlanCatalog.GetLimits(workspace.Plan);
            var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
            if (usage.StatusPages >= limits.MaxStatusPages)
            {
                return Result.Failure<StatusPageSummaryDto>(Error.Forbidden(
                    "Quota.StatusPagesExceeded",
                    $"Your {limits.DisplayName} plan allows up to {limits.MaxStatusPages} status page(s)."));
            }
        }

        if (request.ClientId.HasValue)
        {
            var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId.Value, ct);
            if (client is null)
            {
                return Result.Failure<StatusPageSummaryDto>(
                    Error.NotFound("Client.NotFound", "Target client was not found in your workspace."));
            }
        }

        var normalizedSlug = StatusPage.NormalizeSlug(request.Slug);
        if (await _pages.SlugExistsAsync(normalizedSlug, excludeStatusPageId: null, ct))
        {
            return Result.Failure<StatusPageSummaryDto>(
                Error.Conflict("StatusPage.SlugTaken", $"Status page slug '{normalizedSlug}' is already in use."));
        }

        var page = new StatusPage(
            _currentUser.WorkspaceId,
            request.ClientId,
            request.Title,
            normalizedSlug,
            request.Description,
            request.LogoUrl,
            request.BrandColorHex,
            request.CustomDomain,
            request.IsPublic);

        await _pages.AddAsync(page, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(GetStatusPagesQueryHandler.ToSummaryDto(page));
    }
}

public sealed record UpdateStatusPageCommand(
    Guid StatusPageId,
    string Title,
    string? Description,
    string? LogoUrl,
    string? BrandColorHex,
    string? CustomDomain,
    bool IsPublic,
    bool IsEnabled) : IRequest<Result<StatusPageSummaryDto>>;

public sealed class UpdateStatusPageCommandHandler : IRequestHandler<UpdateStatusPageCommand, Result<StatusPageSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IStatusPageRepository _pages;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateStatusPageCommandHandler(
        ICurrentUserService currentUser,
        IStatusPageRepository pages,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _pages = pages;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<StatusPageSummaryDto>> Handle(UpdateStatusPageCommand request, CancellationToken ct)
    {
        var page = await _pages.GetByIdAsync(_currentUser.WorkspaceId, request.StatusPageId, ct);
        if (page is null)
        {
            return Result.Failure<StatusPageSummaryDto>(Error.NotFound("StatusPage.NotFound", "Status page was not found."));
        }

        page.Update(
            request.Title,
            request.Description,
            request.LogoUrl,
            request.BrandColorHex,
            request.CustomDomain,
            request.IsPublic,
            request.IsEnabled);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success(GetStatusPagesQueryHandler.ToSummaryDto(page));
    }
}

public sealed record SetStatusPageMonitorsCommand(
    Guid StatusPageId,
    List<Guid> MonitorIds) : IRequest<Result<StatusPageSummaryDto>>;

public sealed class SetStatusPageMonitorsCommandHandler : IRequestHandler<SetStatusPageMonitorsCommand, Result<StatusPageSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IStatusPageRepository _pages;
    private readonly IMonitorRepository _monitors;
    private readonly IUnitOfWork _unitOfWork;

    public SetStatusPageMonitorsCommandHandler(
        ICurrentUserService currentUser,
        IStatusPageRepository pages,
        IMonitorRepository monitors,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _pages = pages;
        _monitors = monitors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<StatusPageSummaryDto>> Handle(SetStatusPageMonitorsCommand request, CancellationToken ct)
    {
        var page = await _pages.GetByIdAsync(_currentUser.WorkspaceId, request.StatusPageId, ct);
        if (page is null)
        {
            return Result.Failure<StatusPageSummaryDto>(Error.NotFound("StatusPage.NotFound", "Status page was not found."));
        }

        var workspaceMonitors = await _monitors.GetByWorkspaceAsync(_currentUser.WorkspaceId, page.ClientId, null, ct);
        var validIds = workspaceMonitors.Select(m => m.Id).ToHashSet();

        var ordered = request.MonitorIds
            .Distinct()
            .Where(validIds.Contains)
            .Select((id, index) => (id, index))
            .ToList();

        await _pages.ReplaceMonitorsAsync(page.Id, ordered, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var refreshed = await _pages.GetByIdAsync(_currentUser.WorkspaceId, page.Id, ct);
        return Result.Success(GetStatusPagesQueryHandler.ToSummaryDto(refreshed ?? page));
    }
}

public sealed record DeleteStatusPageCommand(Guid StatusPageId) : IRequest<Result>;

public sealed class DeleteStatusPageCommandHandler : IRequestHandler<DeleteStatusPageCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IStatusPageRepository _pages;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteStatusPageCommandHandler(
        ICurrentUserService currentUser,
        IStatusPageRepository pages,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _pages = pages;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteStatusPageCommand request, CancellationToken ct)
    {
        var page = await _pages.GetByIdAsync(_currentUser.WorkspaceId, request.StatusPageId, ct);
        if (page is null)
        {
            return Result.Failure(Error.NotFound("StatusPage.NotFound", "Status page was not found."));
        }

        _pages.Remove(page);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record GetPublicStatusPageQuery(string Slug, string? AccessToken) : IRequest<Result<PublicStatusPageDto>>;

public sealed class GetPublicStatusPageQueryHandler : IRequestHandler<GetPublicStatusPageQuery, Result<PublicStatusPageDto>>
{
    private readonly IStatusPageRepository _pages;
    private readonly IAnalyticsRepository _analytics;
    private readonly IIncidentRepository _incidents;
    private readonly IMaintenanceWindowRepository _maintenance;

    public GetPublicStatusPageQueryHandler(
        IStatusPageRepository pages,
        IAnalyticsRepository analytics,
        IIncidentRepository incidents,
        IMaintenanceWindowRepository maintenance)
    {
        _pages = pages;
        _analytics = analytics;
        _incidents = incidents;
        _maintenance = maintenance;
    }

    public async Task<Result<PublicStatusPageDto>> Handle(GetPublicStatusPageQuery request, CancellationToken ct)
    {
        var page = await _pages.GetBySlugWithMonitorsAsync(request.Slug.Trim().ToLowerInvariant(), ct);
        if (page is null || !page.IsEnabled)
        {
            return Result.Failure<PublicStatusPageDto>(Error.NotFound("StatusPage.NotFound", "Status page was not found."));
        }

        if (!page.CanAccess(request.AccessToken))
        {
            return Result.Failure<PublicStatusPageDto>(
                Error.Forbidden("StatusPage.AccessDenied", "A valid access token is required to view this private status page."));
        }

        var now = DateTime.UtcNow;
        var endDate = DateOnly.FromDateTime(now);
        var startDate = endDate.AddDays(-29);

        var orderedMonitors = page.Monitors
            .OrderBy(pm => pm.DisplayOrder)
            .Select(pm => pm.Monitor)
            .Where(m => m is not null)
            .ToList();

        var monitorIds = orderedMonitors.Select(m => m.Id).ToHashSet();
        var monitorDtos = new List<PublicStatusMonitorDto>(orderedMonitors.Count);

        foreach (var monitor in orderedMonitors)
        {
            var daily = await _analytics.GetMonitorDailyUptimeAsync(monitor.Id, startDate, endDate, ct);
            var totalChecks = daily.Sum(d => d.TotalChecks);
            var successChecks = daily.Sum(d => d.SuccessfulChecks);
            var uptime30d = totalChecks == 0 ? 100.0 : Math.Round((double)successChecks / totalChecks * 100.0, 2);

            monitorDtos.Add(new PublicStatusMonitorDto(
                monitor.Id,
                monitor.Name,
                monitor.CurrentStatus,
                uptime30d,
                monitor.LastCheckedAtUtc,
                daily));
        }

        var activeIncidents = (await _incidents.GetActiveByWorkspaceAsync(page.WorkspaceId, ct))
            .Where(i => monitorIds.Contains(i.MonitorId))
            .Select(i => new PublicStatusIncidentDto(
                i.Id,
                i.Monitor?.Name ?? string.Empty,
                i.Status,
                i.DiagnosticSummary,
                i.StartedAtUtc,
                i.ResolvedAtUtc))
            .ToList();

        var windows = (await _maintenance.GetByWorkspaceAsync(page.WorkspaceId, activeOnly: true, ct))
            .Where(w =>
                w.Scope == MaintenanceScope.Workspace
                || (w.Scope == MaintenanceScope.Client && page.ClientId.HasValue && w.ClientId == page.ClientId)
                || (w.Scope == MaintenanceScope.Monitor && w.MonitorId.HasValue && monitorIds.Contains(w.MonitorId.Value)))
            .Select(w => new PublicStatusMaintenanceDto(
                w.Title,
                w.Description,
                w.StartsAtUtc,
                w.EndsAtUtc,
                w.IsActiveAt(now)))
            .ToList();

        var overallState = StatusPage.ComputeOverallState(orderedMonitors.Select(m => m.CurrentStatus));

        return Result.Success(new PublicStatusPageDto(
            page.Title,
            page.Slug,
            page.Description,
            page.LogoUrl,
            page.BrandColorHex,
            overallState,
            now,
            monitorDtos,
            activeIncidents,
            windows));
    }
}
