using Microsoft.EntityFrameworkCore;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class WorkspaceRepository : IWorkspaceRepository
{
    private readonly PulseWatchDbContext _db;

    public WorkspaceRepository(PulseWatchDbContext db) => _db = db;

    public Task<Workspace?> GetByIdAsync(Guid workspaceId, CancellationToken ct) =>
        _db.Workspaces.FirstOrDefaultAsync(w => w.Id == workspaceId, ct);

    public async Task<WorkspaceUsageCounts> GetUsageCountsAsync(Guid workspaceId, CancellationToken ct)
    {
        var activeClients = await _db.Clients.CountAsync(c => c.WorkspaceId == workspaceId && c.IsActive, ct);
        var monitors = await _db.Monitors.CountAsync(m => m.WorkspaceId == workspaceId, ct);
        var alertChannels = await _db.AlertChannels.CountAsync(a => a.WorkspaceId == workspaceId, ct);
        var statusPages = await _db.StatusPages.CountAsync(s => s.WorkspaceId == workspaceId, ct);
        var activeApiKeys = await _db.ApiKeys.CountAsync(k => k.WorkspaceId == workspaceId && !k.IsRevoked, ct);

        return new WorkspaceUsageCounts(activeClients, monitors, alertChannels, statusPages, activeApiKeys);
    }
}
