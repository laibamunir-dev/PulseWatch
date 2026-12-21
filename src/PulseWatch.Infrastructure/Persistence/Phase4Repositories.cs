using Microsoft.EntityFrameworkCore;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class MaintenanceLogRepository : IMaintenanceLogRepository
{
    private readonly PulseWatchDbContext _db;

    public MaintenanceLogRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<MaintenanceLog>> GetByWorkspaceAsync(
        Guid workspaceId,
        Guid? clientId,
        Guid? monitorId,
        MaintenanceLogStatus? status,
        MaintenanceCategory? category,
        int take,
        CancellationToken ct)
    {
        var query = _db.MaintenanceLogs
            .Include(l => l.Client)
            .Include(l => l.Monitor)
            .Where(l => l.WorkspaceId == workspaceId);

        if (clientId.HasValue)
        {
            query = query.Where(l => l.ClientId == clientId.Value);
        }

        if (monitorId.HasValue)
        {
            query = query.Where(l => l.MonitorId == monitorId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(l => l.Category == category.Value);
        }

        return query
            .OrderByDescending(l => l.PerformedAtUtc)
            .Take(take)
            .ToListAsync(ct);
    }

    public Task<List<MaintenanceLog>> GetClientVisibleAsync(Guid clientId, DateTime sinceUtc, int take, CancellationToken ct) =>
        _db.MaintenanceLogs
            .Include(l => l.Monitor)
            .Where(l => l.ClientId == clientId && l.VisibleToClient && l.PerformedAtUtc >= sinceUtc)
            .OrderByDescending(l => l.PerformedAtUtc)
            .Take(take)
            .ToListAsync(ct);

    public Task<MaintenanceLog?> GetByIdAsync(Guid workspaceId, Guid logId, CancellationToken ct) =>
        _db.MaintenanceLogs
            .Include(l => l.Client)
            .Include(l => l.Monitor)
            .FirstOrDefaultAsync(l => l.WorkspaceId == workspaceId && l.Id == logId, ct);

    public Task AddAsync(MaintenanceLog log, CancellationToken ct) =>
        _db.MaintenanceLogs.AddAsync(log, ct).AsTask();

    public void Remove(MaintenanceLog log) => _db.MaintenanceLogs.Remove(log);
}
