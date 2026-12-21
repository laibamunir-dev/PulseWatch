using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Application.Features.Monitors;

public sealed record MonitorSummaryDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    string Name,
    string Url,
    MonitorType MonitorType,
    string HttpMethod,
    int ExpectedStatusCode,
    string? ExpectedKeyword,
    int IntervalSeconds,
    int TimeoutSeconds,
    int FailureThreshold,
    int ConsecutiveFailures,
    MonitorStatus CurrentStatus,
    bool IsPaused,
    DateTime? LastCheckedAtUtc,
    DateTime NextCheckAtUtc,
    DateTime? SslExpiresAtUtc);

public sealed record MonitorCheckDto(
    Guid Id,
    bool IsSuccess,
    int? StatusCode,
    int ResponseTimeMs,
    FailureType FailureType,
    string? DiagnosticMessage,
    DateTime CheckedAtUtc);

public sealed record MonitorDetailDto(
    MonitorSummaryDto Monitor,
    double Uptime24HoursPercent,
    double Uptime30DaysPercent,
    double AverageResponseTimeMs,
    List<MonitorCheckDto> RecentChecks);

public sealed record CreateMonitorCommand(
    Guid ClientId,
    string Name,
    string Url,
    MonitorType MonitorType,
    string HttpMethod = "GET",
    int ExpectedStatusCode = 200,
    string? ExpectedKeyword = null,
    int IntervalSeconds = 60,
    int TimeoutSeconds = 10,
    int FailureThreshold = 2) : IRequest<Result<MonitorSummaryDto>>;

public sealed class CreateMonitorCommandValidator : AbstractValidator<CreateMonitorCommand>
{
    private static readonly string[] AllowedMethods = ["GET", "HEAD", "POST"];

    public CreateMonitorCommandValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.Url)
            .NotEmpty()
            .MaximumLength(1000)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                         && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            .WithMessage("Url must be a valid absolute HTTP or HTTPS URL.");

        RuleFor(x => x.HttpMethod)
            .NotEmpty()
            .Must(m => AllowedMethods.Contains(m.Trim().ToUpperInvariant()))
            .WithMessage("HttpMethod must be GET, HEAD, or POST.");

        RuleFor(x => x.ExpectedStatusCode).InclusiveBetween(100, 599);
        RuleFor(x => x.IntervalSeconds).InclusiveBetween(30, 3600);
        RuleFor(x => x.TimeoutSeconds).InclusiveBetween(2, 30);
        RuleFor(x => x.FailureThreshold).InclusiveBetween(1, 5);
        RuleFor(x => x.ExpectedKeyword)
            .NotEmpty()
            .When(x => x.MonitorType == MonitorType.Keyword)
            .WithMessage("ExpectedKeyword is required for Keyword monitors.");
    }
}

public sealed class CreateMonitorCommandHandler : IRequestHandler<CreateMonitorCommand, Result<MonitorSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IClientRepository _clients;
    private readonly IMonitorRepository _monitors;
    private readonly ISsrfUrlValidator _ssrfValidator;
    private readonly IUnitOfWork _unitOfWork;

    public CreateMonitorCommandHandler(
        ICurrentUserService currentUser,
        IWorkspaceRepository workspaces,
        IClientRepository clients,
        IMonitorRepository monitors,
        ISsrfUrlValidator ssrfValidator,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
        _clients = clients;
        _monitors = monitors;
        _ssrfValidator = ssrfValidator;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MonitorSummaryDto>> Handle(CreateMonitorCommand request, CancellationToken ct)
    {
        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is not null)
        {
            var limits = PlanCatalog.GetLimits(workspace.Plan);
            var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
            if (usage.Monitors >= limits.MaxMonitors)
            {
                return Result.Failure<MonitorSummaryDto>(Error.Forbidden(
                    "Quota.MonitorsExceeded",
                    $"Your {limits.DisplayName} plan allows up to {limits.MaxMonitors} monitors. Upgrade to add more."));
            }

            if (request.IntervalSeconds < limits.MinIntervalSeconds)
            {
                return Result.Failure<MonitorSummaryDto>(Error.Forbidden(
                    "Quota.IntervalRestricted",
                    $"Your {limits.DisplayName} plan requires a minimum check interval of {limits.MinIntervalSeconds}s."));
            }
        }

        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null || !client.IsActive)
        {
            return Result.Failure<MonitorSummaryDto>(
                Error.NotFound("Client.NotFound", "Target client does not exist in your workspace."));
        }

        var (isAllowed, reason) = await _ssrfValidator.ValidateUrlAsync(request.Url, ct);
        if (!isAllowed)
        {
            return Result.Failure<MonitorSummaryDto>(
                Error.Validation("Monitor.SsrfBlocked", reason ?? "Target URL is not permitted for monitoring."));
        }

        var monitor = new MonitorTarget(
            _currentUser.WorkspaceId,
            client.Id,
            request.Name,
            request.Url,
            request.MonitorType,
            request.HttpMethod,
            request.ExpectedStatusCode,
            request.ExpectedKeyword,
            request.IntervalSeconds,
            request.TimeoutSeconds,
            request.FailureThreshold);

        await _monitors.AddAsync(monitor, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(ToSummaryDto(monitor, client.Name));
    }

    internal static MonitorSummaryDto ToSummaryDto(MonitorTarget m, string clientName) => new(
        m.Id,
        m.ClientId,
        clientName,
        m.Name,
        m.Url,
        m.MonitorType,
        m.HttpMethod,
        m.ExpectedStatusCode,
        m.ExpectedKeyword,
        m.IntervalSeconds,
        m.TimeoutSeconds,
        m.FailureThreshold,
        m.ConsecutiveFailures,
        m.CurrentStatus,
        m.IsPaused,
        m.LastCheckedAtUtc,
        m.NextCheckAtUtc,
        m.SslExpiresAtUtc);
}

public sealed record GetMonitorsQuery(
    Guid? ClientId = null,
    MonitorStatus? Status = null) : IRequest<Result<List<MonitorSummaryDto>>>;

public sealed class GetMonitorsQueryHandler : IRequestHandler<GetMonitorsQuery, Result<List<MonitorSummaryDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;

    public GetMonitorsQueryHandler(ICurrentUserService currentUser, IMonitorRepository monitors)
    {
        _currentUser = currentUser;
        _monitors = monitors;
    }

    public async Task<Result<List<MonitorSummaryDto>>> Handle(GetMonitorsQuery request, CancellationToken ct)
    {
        var monitors = await _monitors.GetByWorkspaceAsync(
            _currentUser.WorkspaceId,
            request.ClientId,
            request.Status,
            ct);

        var dtos = monitors
            .Select(m => CreateMonitorCommandHandler.ToSummaryDto(m, m.Client?.Name ?? string.Empty))
            .ToList();

        return Result.Success(dtos);
    }
}

public sealed record GetMonitorByIdQuery(Guid MonitorId, int RecentChecks = 30) : IRequest<Result<MonitorDetailDto>>;

public sealed class GetMonitorByIdQueryHandler : IRequestHandler<GetMonitorByIdQuery, Result<MonitorDetailDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;

    public GetMonitorByIdQueryHandler(ICurrentUserService currentUser, IMonitorRepository monitors)
    {
        _currentUser = currentUser;
        _monitors = monitors;
    }

    public async Task<Result<MonitorDetailDto>> Handle(GetMonitorByIdQuery request, CancellationToken ct)
    {
        var count = Math.Clamp(request.RecentChecks, 1, 100);
        var monitor = await _monitors.GetByIdWithRecentChecksAsync(_currentUser.WorkspaceId, request.MonitorId, count, ct);
        if (monitor is null)
        {
            return Result.Failure<MonitorDetailDto>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        var now = DateTime.UtcNow;
        var uptime24h = await _monitors.CalculateUptimePercentageAsync(monitor.Id, now.AddHours(-24), ct);
        var uptime30d = await _monitors.CalculateUptimePercentageAsync(monitor.Id, now.AddDays(-30), ct);

        var checks = monitor.Checks
            .OrderByDescending(c => c.CheckedAtUtc)
            .Select(c => new MonitorCheckDto(
                c.Id,
                c.IsSuccess,
                c.StatusCode,
                c.ResponseTimeMs,
                c.FailureType,
                c.DiagnosticMessage,
                c.CheckedAtUtc))
            .ToList();

        var avgResponseMs = checks.Count > 0 ? Math.Round(checks.Average(c => c.ResponseTimeMs), 1) : 0;

        return Result.Success(new MonitorDetailDto(
            CreateMonitorCommandHandler.ToSummaryDto(monitor, monitor.Client?.Name ?? string.Empty),
            uptime24h,
            uptime30d,
            avgResponseMs,
            checks));
    }
}

public sealed record TogglePauseMonitorCommand(Guid MonitorId, bool IsPaused) : IRequest<Result<MonitorSummaryDto>>;

public sealed class TogglePauseMonitorCommandHandler : IRequestHandler<TogglePauseMonitorCommand, Result<MonitorSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IUnitOfWork _unitOfWork;

    public TogglePauseMonitorCommandHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MonitorSummaryDto>> Handle(TogglePauseMonitorCommand request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure<MonitorSummaryDto>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        monitor.SetPaused(request.IsPaused);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(CreateMonitorCommandHandler.ToSummaryDto(monitor, monitor.Client?.Name ?? string.Empty));
    }
}

public sealed record DeleteMonitorCommand(Guid MonitorId) : IRequest<Result>;

public sealed class DeleteMonitorCommandHandler : IRequestHandler<DeleteMonitorCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteMonitorCommandHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteMonitorCommand request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        _monitors.Remove(monitor);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
