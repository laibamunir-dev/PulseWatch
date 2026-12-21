using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Abstractions;

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

public interface IClientRepository
{
    Task<List<Client>> GetByWorkspaceAsync(Guid workspaceId, bool includeInactive, CancellationToken ct);
    Task<Client?> GetByIdAsync(Guid workspaceId, Guid clientId, CancellationToken ct);
    Task<Client?> GetByPortalSlugAsync(string portalSlug, CancellationToken ct);
    Task<bool> PortalSlugExistsAsync(string portalSlug, Guid? excludeClientId, CancellationToken ct);
    Task AddAsync(Client client, CancellationToken ct);
}

public interface IMonitorRepository
{
    Task<List<MonitorTarget>> GetByWorkspaceAsync(
        Guid workspaceId,
        Guid? clientId,
        MonitorStatus? status,
        CancellationToken ct);

    Task<MonitorTarget?> GetByIdWithRecentChecksAsync(
        Guid workspaceId,
        Guid monitorId,
        int recentChecksCount,
        CancellationToken ct);

    Task<MonitorTarget?> GetByIdAsync(Guid workspaceId, Guid monitorId, CancellationToken ct);
    Task<MonitorTarget?> GetByIdForWorkerAsync(Guid monitorId, CancellationToken ct);
    Task AddAsync(MonitorTarget monitor, CancellationToken ct);
    void Remove(MonitorTarget monitor);
    Task AddCheckAsync(MonitorCheck check, CancellationToken ct);
    Task<double> CalculateUptimePercentageAsync(Guid monitorId, DateTime sinceUtc, CancellationToken ct);
    Task<DateTime?> GetLastSuccessfulCheckTimeAsync(Guid monitorId, CancellationToken ct);
    Task<List<Guid>> ClaimDueMonitorIdsAsync(int batchSize, TimeSpan leaseDuration, CancellationToken ct);
    Task<List<MonitorTarget>> GetHttpsMonitorsDueForSslCheckAsync(DateTime olderThanUtc, int batchSize, CancellationToken ct);
}

public interface IIncidentRepository
{
    Task<List<Incident>> GetActiveByWorkspaceAsync(Guid workspaceId, CancellationToken ct);

    Task<List<Incident>> GetByWorkspaceAsync(
        Guid workspaceId,
        IncidentStatus? status,
        Guid? monitorId,
        Guid? clientId,
        int take,
        CancellationToken ct);

    Task<Incident?> GetByIdWithTimelineAsync(Guid workspaceId, Guid incidentId, CancellationToken ct);
    Task<Incident?> GetOpenForMonitorAsync(Guid monitorId, CancellationToken ct);
    Task<int> CountRecentForMonitorAsync(Guid monitorId, DateTime sinceUtc, CancellationToken ct);
    Task AddAsync(Incident incident, CancellationToken ct);
    Task AddTimelineEventAsync(IncidentTimelineEvent timelineEvent, CancellationToken ct);
}

public interface IMaintenanceWindowRepository
{
    Task<List<MaintenanceWindow>> GetByWorkspaceAsync(Guid workspaceId, bool activeOnly, CancellationToken ct);
    Task<MaintenanceWindow?> GetByIdAsync(Guid workspaceId, Guid windowId, CancellationToken ct);
    Task<bool> HasActiveWindowAsync(Guid workspaceId, Guid clientId, Guid monitorId, DateTime utcNow, CancellationToken ct);
    Task AddAsync(MaintenanceWindow window, CancellationToken ct);
}

public interface IAlertChannelRepository
{
    Task<List<AlertChannel>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct);
    Task<AlertChannel?> GetByIdAsync(Guid workspaceId, Guid channelId, CancellationToken ct);
    Task<List<AlertChannel>> GetMatchingChannelsAsync(Guid workspaceId, Guid clientId, AlertEventType eventType, CancellationToken ct);
    Task AddAsync(AlertChannel channel, CancellationToken ct);
    void Remove(AlertChannel channel);
    Task AddDeliveryLogAsync(AlertDeliveryLog log, CancellationToken ct);
    Task<List<AlertDeliveryLog>> GetRecentDeliveryLogsAsync(Guid workspaceId, int take, CancellationToken ct);
    Task<bool> HasRecentSslAlertAsync(Guid monitorId, DateTime sinceUtc, CancellationToken ct);
}

public interface IStatusPageRepository
{
    Task<List<StatusPage>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct);
    Task<StatusPage?> GetByIdAsync(Guid workspaceId, Guid statusPageId, CancellationToken ct);
    Task<StatusPage?> GetBySlugWithMonitorsAsync(string slug, CancellationToken ct);
    Task<bool> SlugExistsAsync(string slug, Guid? excludeStatusPageId, CancellationToken ct);
    Task AddAsync(StatusPage statusPage, CancellationToken ct);
    void Remove(StatusPage statusPage);
    Task ReplaceMonitorsAsync(Guid statusPageId, List<(Guid MonitorId, int DisplayOrder)> monitors, CancellationToken ct);
}

public sealed record DailyUptimePoint(
    DateOnly DateUtc,
    int TotalChecks,
    int SuccessfulChecks,
    double UptimePercentage,
    double AverageResponseTimeMs,
    int IncidentCount,
    int TotalDowntimeSeconds);

public interface IAnalyticsRepository
{
    Task<List<DailyUptimePoint>> GetMonitorDailyUptimeAsync(Guid monitorId, DateOnly startDateUtc, DateOnly endDateUtc, CancellationToken ct);
    Task UpsertDailyRollupsForDateAsync(DateOnly dateUtc, CancellationToken ct);
}

public interface IMaintenanceLogRepository
{
    Task<List<MaintenanceLog>> GetByWorkspaceAsync(
        Guid workspaceId,
        Guid? clientId,
        Guid? monitorId,
        MaintenanceLogStatus? status,
        MaintenanceCategory? category,
        int take,
        CancellationToken ct);

    Task<List<MaintenanceLog>> GetClientVisibleAsync(Guid clientId, DateTime sinceUtc, int take, CancellationToken ct);
    Task<MaintenanceLog?> GetByIdAsync(Guid workspaceId, Guid logId, CancellationToken ct);
    Task AddAsync(MaintenanceLog log, CancellationToken ct);
    void Remove(MaintenanceLog log);
}

public interface IDeploymentRepository
{
    Task<GitHubWebhookConfig?> GetWebhookConfigAsync(Guid monitorId, CancellationToken ct);
    Task<GitHubWebhookConfig?> GetWebhookConfigForWorkspaceAsync(Guid workspaceId, Guid monitorId, CancellationToken ct);
    Task AddWebhookConfigAsync(GitHubWebhookConfig config, CancellationToken ct);
    Task AddDeploymentAsync(DeploymentEvent deployment, CancellationToken ct);
    Task<List<DeploymentEvent>> GetDeploymentsByWorkspaceAsync(Guid workspaceId, Guid? monitorId, int take, CancellationToken ct);
    Task<DeploymentEvent?> GetMostRecentDeploymentBeforeAsync(
        Guid monitorId,
        DateTime incidentStartedAtUtc,
        DateTime earliestAllowedUtc,
        CancellationToken ct);
}

public interface IApiKeyRepository
{
    Task<List<ApiKey>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct);
    Task<ApiKey?> GetByIdAsync(Guid workspaceId, Guid apiKeyId, CancellationToken ct);
    Task<ApiKey?> GetByHashAsync(string keyHash, CancellationToken ct);
    Task AddAsync(ApiKey apiKey, CancellationToken ct);
}

public sealed record WorkspaceUsageCounts(
    int ActiveClients,
    int Monitors,
    int AlertChannels,
    int StatusPages,
    int ActiveApiKeys);

public interface IWorkspaceRepository
{
    Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken ct);
    Task<WorkspaceUsageCounts> GetUsageCountsAsync(Guid workspaceId, CancellationToken ct);
}
