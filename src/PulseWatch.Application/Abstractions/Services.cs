using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Abstractions;

public interface ICurrentUserService
{
    Guid UserId { get; }
    Guid WorkspaceId { get; }
    string FullName { get; }
    string Email { get; }
    string Role { get; }
    bool IsAuthenticated { get; }
}

public sealed record AuthTokenResponse(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    Guid UserId,
    Guid WorkspaceId,
    string WorkspaceName,
    string FullName,
    string Email,
    string Role);

public sealed record WorkspaceMemberDto(
    Guid UserId,
    string FullName,
    string Email,
    string Role);

public interface IWorkspaceMemberLookup
{
    Task<List<WorkspaceMemberDto>> GetMembersAsync(Guid workspaceId, CancellationToken ct);
    Task<WorkspaceMemberDto?> GetMemberByIdAsync(Guid workspaceId, Guid userId, CancellationToken ct);
}

public interface IIdentityService
{
    Task<Result<AuthTokenResponse>> RegisterAgencyOwnerAsync(
        string workspaceName,
        string fullName,
        string email,
        string password,
        CancellationToken ct);

    Task<Result<AuthTokenResponse>> LoginAsync(
        string email,
        string password,
        CancellationToken ct);

    Task<Result<AuthTokenResponse>> RefreshTokenAsync(
        string refreshToken,
        CancellationToken ct);
}

public sealed record HttpMonitorCheckResult(
    bool IsSuccess,
    int? StatusCode,
    int ResponseTimeMs,
    FailureType FailureType,
    string? DiagnosticMessage,
    DateTime? SslExpiresAtUtc,
    DateTime CheckedAtUtc);

public interface IMonitorHttpChecker
{
    Task<HttpMonitorCheckResult> ExecuteCheckAsync(MonitorTarget monitor, CancellationToken ct);
}

public sealed record SslInspectionResult(
    bool IsValid,
    string? Issuer,
    string? Subject,
    DateTime? ValidFromUtc,
    DateTime? ExpiresAtUtc,
    string? Error,
    DateTime CheckedAtUtc);

public interface ISslCertificateInspector
{
    Task<SslInspectionResult> InspectAsync(string url, CancellationToken ct);
}

public interface ISsrfUrlValidator
{
    Task<(bool IsAllowed, string? Reason)> ValidateUrlAsync(string url, CancellationToken ct);
}

public sealed record MonitorStatusBroadcast(
    Guid WorkspaceId,
    Guid ClientId,
    Guid MonitorId,
    string MonitorName,
    MonitorStatus Status,
    int? StatusCode,
    int ResponseTimeMs,
    FailureType FailureType,
    string? DiagnosticMessage,
    DateTime CheckedAtUtc);

public sealed record IncidentBroadcast(
    Guid WorkspaceId,
    Guid MonitorId,
    Guid IncidentId,
    string MonitorName,
    IncidentStatus Status,
    FailureType FailureType,
    string DiagnosticSummary,
    string SuggestedAction,
    DateTime OccurredAtUtc);

public interface IMonitorRealtimeNotifier
{
    Task NotifyMonitorCheckedAsync(MonitorStatusBroadcast payload, CancellationToken ct);
    Task NotifyIncidentChangedAsync(IncidentBroadcast payload, CancellationToken ct);
}

public sealed record AlertDispatchPayload(
    Guid WorkspaceId,
    Guid ClientId,
    Guid? MonitorId,
    Guid? IncidentId,
    AlertEventType EventType,
    string Title,
    string MonitorName,
    string MonitorUrl,
    string Summary,
    string SuggestedAction,
    DateTime OccurredAtUtc);

public sealed record AlertDeliveryResult(
    bool IsSuccess,
    int AttemptCount,
    int? HttpStatusCode,
    string? ErrorMessage);

public interface IAlertNotificationDispatcher
{
    Task<AlertDeliveryResult> SendToChannelAsync(AlertChannel channel, AlertDispatchPayload payload, CancellationToken ct);
    Task DispatchMatchingAlertsAsync(AlertDispatchPayload payload, CancellationToken ct);
}

public sealed record ClientPdfMonitorRow(
    string MonitorName,
    string Url,
    string CurrentStatus,
    double UptimePercentage,
    double AverageResponseTimeMs,
    int IncidentCount,
    int TotalDowntimeSeconds,
    string SslHealth);

public sealed record ClientPdfIncidentRow(
    string MonitorName,
    string FailureType,
    string Status,
    DateTime StartedAtUtc,
    int DurationSeconds,
    string DiagnosticSummary);

public sealed record ClientPdfMaintenanceRow(
    DateTime PerformedAtUtc,
    string Category,
    string Title,
    string Status,
    string WorkSummary,
    int? TimeSpentMinutes);

public sealed record ClientPdfReportData(
    string AgencyName,
    string ClientName,
    string ClientEmail,
    int PeriodDays,
    DateTime GeneratedAtUtc,
    double OverallUptimePercentage,
    double AverageResponseTimeMs,
    int TotalMonitors,
    int TotalIncidents,
    int TotalDowntimeSeconds,
    int CompletedMaintenanceCount,
    List<ClientPdfMonitorRow> Monitors,
    List<ClientPdfIncidentRow> Incidents,
    List<ClientPdfMaintenanceRow> MaintenanceLogs);

public interface IClientPdfReportGenerator
{
    byte[] Generate(ClientPdfReportData data);
}
