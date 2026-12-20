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
    Task<List<Guid>> ClaimDueMonitorIdsAsync(int batchSize, TimeSpan leaseDuration, CancellationToken ct);
}

public interface IIncidentRepository
{
    Task<List<Incident>> GetActiveByWorkspaceAsync(Guid workspaceId, CancellationToken ct);
    Task<Incident?> GetOpenForMonitorAsync(Guid monitorId, CancellationToken ct);
    Task AddAsync(Incident incident, CancellationToken ct);
}
