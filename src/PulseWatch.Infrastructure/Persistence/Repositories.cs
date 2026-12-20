using Microsoft.EntityFrameworkCore;
using Npgsql;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class UnitOfWork : IUnitOfWork
{
    private readonly PulseWatchDbContext _db;

    public UnitOfWork(PulseWatchDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken ct = default) => _db.SaveChangesAsync(ct);
}

public sealed class ClientRepository : IClientRepository
{
    private readonly PulseWatchDbContext _db;

    public ClientRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<Client>> GetByWorkspaceAsync(Guid workspaceId, bool includeInactive, CancellationToken ct)
    {
        var query = _db.Clients
            .Include(c => c.Monitors)
            .Where(c => c.WorkspaceId == workspaceId);

        if (!includeInactive)
        {
            query = query.Where(c => c.IsActive);
        }

        return query.OrderBy(c => c.Name).ToListAsync(ct);
    }

    public Task<Client?> GetByIdAsync(Guid workspaceId, Guid clientId, CancellationToken ct) =>
        _db.Clients
            .Include(c => c.Monitors)
            .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.Id == clientId, ct);

    public Task AddAsync(Client client, CancellationToken ct) =>
        _db.Clients.AddAsync(client, ct).AsTask();
}

public sealed class MonitorRepository : IMonitorRepository
{
    private readonly PulseWatchDbContext _db;

    public MonitorRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<MonitorTarget>> GetByWorkspaceAsync(
        Guid workspaceId,
        Guid? clientId,
        MonitorStatus? status,
        CancellationToken ct)
    {
        var query = _db.Monitors
            .Include(m => m.Client)
            .Where(m => m.WorkspaceId == workspaceId);

        if (clientId.HasValue)
        {
            query = query.Where(m => m.ClientId == clientId.Value);
        }

        if (status.HasValue)
        {
            query = query.Where(m => m.CurrentStatus == status.Value);
        }

        return query.OrderBy(m => m.Name).ToListAsync(ct);
    }

    public Task<MonitorTarget?> GetByIdWithRecentChecksAsync(
        Guid workspaceId,
        Guid monitorId,
        int recentChecksCount,
        CancellationToken ct) =>
        _db.Monitors
            .Include(m => m.Client)
            .Include(m => m.Checks
                .OrderByDescending(c => c.CheckedAtUtc)
                .Take(recentChecksCount))
            .FirstOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.Id == monitorId, ct);

    public Task<MonitorTarget?> GetByIdAsync(Guid workspaceId, Guid monitorId, CancellationToken ct) =>
        _db.Monitors
            .Include(m => m.Client)
            .FirstOrDefaultAsync(m => m.WorkspaceId == workspaceId && m.Id == monitorId, ct);

    public Task<MonitorTarget?> GetByIdForWorkerAsync(Guid monitorId, CancellationToken ct) =>
        _db.Monitors
            .Include(m => m.Client)
            .FirstOrDefaultAsync(m => m.Id == monitorId, ct);

    public Task AddAsync(MonitorTarget monitor, CancellationToken ct) =>
        _db.Monitors.AddAsync(monitor, ct).AsTask();

    public void Remove(MonitorTarget monitor) => _db.Monitors.Remove(monitor);

    public Task AddCheckAsync(MonitorCheck check, CancellationToken ct) =>
        _db.MonitorChecks.AddAsync(check, ct).AsTask();

    public async Task<double> CalculateUptimePercentageAsync(Guid monitorId, DateTime sinceUtc, CancellationToken ct)
    {
        var stats = await _db.MonitorChecks
            .Where(c => c.MonitorId == monitorId && c.CheckedAtUtc >= sinceUtc)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Success = g.Count(c => c.IsSuccess)
            })
            .FirstOrDefaultAsync(ct);

        if (stats is null || stats.Total == 0)
        {
            return 100.0;
        }

        return Math.Round((double)stats.Success / stats.Total * 100.0, 2);
    }

    /// <summary>
    /// Atomically claims due monitors using PostgreSQL FOR UPDATE SKIP LOCKED
    /// so multiple worker instances never execute duplicate checks simultaneously.
    /// </summary>
    public async Task<List<Guid>> ClaimDueMonitorIdsAsync(int batchSize, TimeSpan leaseDuration, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var leaseUntil = now.Add(leaseDuration);

        const string sql = """
            UPDATE monitors
            SET next_check_at_utc = @leaseUntil
            WHERE id IN (
                SELECT id
                FROM monitors
                WHERE is_paused = FALSE
                  AND next_check_at_utc <= @now
                ORDER BY next_check_at_utc ASC
                LIMIT @batchSize
                FOR UPDATE SKIP LOCKED
            )
            RETURNING id;
            """;

        var claimedIds = new List<Guid>();
        var connection = _db.Database.GetDbConnection();
        var shouldClose = connection.State != System.Data.ConnectionState.Open;

        if (shouldClose)
        {
            await connection.OpenAsync(ct);
        }

        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = sql;
            command.Parameters.Add(new NpgsqlParameter("leaseUntil", leaseUntil));
            command.Parameters.Add(new NpgsqlParameter("now", now));
            command.Parameters.Add(new NpgsqlParameter("batchSize", batchSize));

            await using var reader = await command.ExecuteReaderAsync(ct);
            while (await reader.ReadAsync(ct))
            {
                claimedIds.Add(reader.GetGuid(0));
            }
        }
        finally
        {
            if (shouldClose)
            {
                await connection.CloseAsync();
            }
        }

        return claimedIds;
    }
}

public sealed class IncidentRepository : IIncidentRepository
{
    private readonly PulseWatchDbContext _db;

    public IncidentRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<Incident>> GetActiveByWorkspaceAsync(Guid workspaceId, CancellationToken ct) =>
        _db.Incidents
            .Include(i => i.Monitor)
                .ThenInclude(m => m.Client)
            .Where(i => i.WorkspaceId == workspaceId && i.Status != IncidentStatus.Resolved)
            .OrderByDescending(i => i.StartedAtUtc)
            .ToListAsync(ct);

    public Task<Incident?> GetOpenForMonitorAsync(Guid monitorId, CancellationToken ct) =>
        _db.Incidents
            .Where(i => i.MonitorId == monitorId && i.Status != IncidentStatus.Resolved)
            .OrderByDescending(i => i.StartedAtUtc)
            .FirstOrDefaultAsync(ct);

    public Task AddAsync(Incident incident, CancellationToken ct) =>
        _db.Incidents.AddAsync(incident, ct).AsTask();
}
