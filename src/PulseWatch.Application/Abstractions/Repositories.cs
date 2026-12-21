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
