using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.Ssl;

public sealed record MonitorSslStatusDto(
    Guid MonitorId,
    string MonitorName,
    Guid ClientId,
    string ClientName,
    string Url,
    SslHealthStatus HealthStatus,
    bool? IsValid,
    string? Issuer,
    string? Subject,
    DateTime? ValidFromUtc,
    DateTime? ExpiresAtUtc,
    int? DaysRemaining,
    string? Error,
    DateTime? LastCheckedAtUtc);

public sealed record SslOverviewDto(
    int TotalHttpsMonitors,
    int HealthyCount,
    int ExpiringSoonCount,
    int CriticalCount,
    int ExpiredCount,
    int InvalidCount,
    int PendingCount,
    List<MonitorSslStatusDto> Monitors);

public sealed record GetSslStatusOverviewQuery(Guid? ClientId = null) : IRequest<Result<SslOverviewDto>>;

public sealed class GetSslStatusOverviewQueryHandler : IRequestHandler<GetSslStatusOverviewQuery, Result<SslOverviewDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;

    public GetSslStatusOverviewQueryHandler(ICurrentUserService currentUser, IMonitorRepository monitors)
    {
        _currentUser = currentUser;
        _monitors = monitors;
    }

    public async Task<Result<SslOverviewDto>> Handle(GetSslStatusOverviewQuery request, CancellationToken ct)
    {
        var monitors = await _monitors.GetByWorkspaceAsync(
            _currentUser.WorkspaceId,
            request.ClientId,
            status: null,
            ct);

        var now = DateTime.UtcNow;
        var httpsItems = monitors
            .Where(m => m.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            .Select(m => ToSslDto(m, now))
            .OrderBy(x => x.DaysRemaining ?? int.MaxValue)
            .ThenBy(x => x.MonitorName)
            .ToList();

        return Result.Success(new SslOverviewDto(
            httpsItems.Count,
            httpsItems.Count(x => x.HealthStatus == SslHealthStatus.Healthy),
            httpsItems.Count(x => x.HealthStatus == SslHealthStatus.ExpiringSoon),
            httpsItems.Count(x => x.HealthStatus == SslHealthStatus.Critical),
            httpsItems.Count(x => x.HealthStatus == SslHealthStatus.Expired),
            httpsItems.Count(x => x.HealthStatus == SslHealthStatus.Invalid),
            httpsItems.Count(x => x.HealthStatus == SslHealthStatus.Pending),
            httpsItems));
    }

    internal static MonitorSslStatusDto ToSslDto(Domain.Entities.MonitorTarget m, DateTime utcNow)
    {
        int? daysRemaining = m.SslExpiresAtUtc.HasValue
            ? (int)Math.Floor((m.SslExpiresAtUtc.Value - utcNow).TotalDays)
            : null;

        return new MonitorSslStatusDto(
            m.Id,
            m.Name,
            m.ClientId,
            m.Client?.Name ?? string.Empty,
            m.Url,
            m.GetSslHealthStatus(utcNow),
            m.SslIsValid,
            m.SslIssuer,
            m.SslSubject,
            m.SslValidFromUtc,
            m.SslExpiresAtUtc,
            daysRemaining,
            m.SslError,
            m.LastSslCheckedAtUtc);
    }
}

public sealed record InspectMonitorSslNowCommand(Guid MonitorId) : IRequest<Result<MonitorSslStatusDto>>;

public sealed class InspectMonitorSslNowCommandHandler
    : IRequestHandler<InspectMonitorSslNowCommand, Result<MonitorSslStatusDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly ISslCertificateInspector _sslInspector;
    private readonly IUnitOfWork _unitOfWork;

    public InspectMonitorSslNowCommandHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        ISslCertificateInspector sslInspector,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _sslInspector = sslInspector;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MonitorSslStatusDto>> Handle(InspectMonitorSslNowCommand request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure<MonitorSslStatusDto>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        if (!monitor.Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<MonitorSslStatusDto>(
                Error.Validation("Monitor.NotHttps", "SSL inspection is only supported for HTTPS monitors."));
        }

        var inspection = await _sslInspector.InspectAsync(monitor.Url, ct);
        monitor.RecordSslInspection(
            inspection.IsValid,
            inspection.Issuer,
            inspection.Subject,
            inspection.ValidFromUtc,
            inspection.ExpiresAtUtc,
            inspection.Error,
            inspection.CheckedAtUtc);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(GetSslStatusOverviewQueryHandler.ToSslDto(monitor, DateTime.UtcNow));
    }
}
