using Microsoft.EntityFrameworkCore;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class AlertChannelRepository : IAlertChannelRepository
{
    private readonly PulseWatchDbContext _db;

    public AlertChannelRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<AlertChannel>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct) =>
        _db.AlertChannels
            .Include(c => c.Client)
            .Where(c => c.WorkspaceId == workspaceId)
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

    public Task<AlertChannel?> GetByIdAsync(Guid workspaceId, Guid channelId, CancellationToken ct) =>
        _db.AlertChannels
            .Include(c => c.Client)
            .FirstOrDefaultAsync(c => c.WorkspaceId == workspaceId && c.Id == channelId, ct);

    public async Task<List<AlertChannel>> GetMatchingChannelsAsync(
        Guid workspaceId,
        Guid clientId,
        AlertEventType eventType,
        CancellationToken ct)
    {
        var candidates = await _db.AlertChannels
            .Where(c => c.WorkspaceId == workspaceId
                && c.IsEnabled
                && (c.ClientId == null || c.ClientId == clientId))
            .ToListAsync(ct);

        return candidates.Where(c => c.ShouldReceive(workspaceId, clientId, eventType)).ToList();
    }

    public Task AddAsync(AlertChannel channel, CancellationToken ct) =>
        _db.AlertChannels.AddAsync(channel, ct).AsTask();

    public void Remove(AlertChannel channel) => _db.AlertChannels.Remove(channel);

    public Task AddDeliveryLogAsync(AlertDeliveryLog log, CancellationToken ct) =>
        _db.AlertDeliveryLogs.AddAsync(log, ct).AsTask();

    public Task<List<AlertDeliveryLog>> GetRecentDeliveryLogsAsync(Guid workspaceId, int take, CancellationToken ct) =>
        _db.AlertDeliveryLogs
            .Include(l => l.AlertChannel)
            .Where(l => l.WorkspaceId == workspaceId)
            .OrderByDescending(l => l.SentAtUtc)
            .Take(take)
            .ToListAsync(ct);

    public Task<bool> HasRecentSslAlertAsync(Guid monitorId, DateTime sinceUtc, CancellationToken ct) =>
        _db.AlertDeliveryLogs.AnyAsync(l =>
            l.MonitorId == monitorId
            && l.EventType == AlertEventType.SslExpiring
            && l.IsSuccess
            && l.SentAtUtc >= sinceUtc, ct);
}

public sealed class StatusPageRepository : IStatusPageRepository
{
    private readonly PulseWatchDbContext _db;

    public StatusPageRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<StatusPage>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct) =>
        _db.StatusPages
            .Include(p => p.Client)
            .Include(p => p.Monitors)
            .Where(p => p.WorkspaceId == workspaceId)
            .OrderBy(p => p.Title)
            .ToListAsync(ct);

    public Task<StatusPage?> GetByIdAsync(Guid workspaceId, Guid statusPageId, CancellationToken ct) =>
        _db.StatusPages
            .Include(p => p.Client)
            .Include(p => p.Monitors)
            .FirstOrDefaultAsync(p => p.WorkspaceId == workspaceId && p.Id == statusPageId, ct);

    public Task<StatusPage?> GetBySlugWithMonitorsAsync(string slug, CancellationToken ct) =>
        _db.StatusPages
            .Include(p => p.Monitors)
                .ThenInclude(pm => pm.Monitor)
            .FirstOrDefaultAsync(p => p.Slug == slug, ct);

    public Task<bool> SlugExistsAsync(string slug, Guid? excludeStatusPageId, CancellationToken ct) =>
        _db.StatusPages.AnyAsync(p =>
            p.Slug == slug && (!excludeStatusPageId.HasValue || p.Id != excludeStatusPageId.Value), ct);

    public Task AddAsync(StatusPage statusPage, CancellationToken ct) =>
        _db.StatusPages.AddAsync(statusPage, ct).AsTask();

    public void Remove(StatusPage statusPage) => _db.StatusPages.Remove(statusPage);

    public async Task ReplaceMonitorsAsync(
        Guid statusPageId,
        List<(Guid MonitorId, int DisplayOrder)> monitors,
        CancellationToken ct)
    {
        var existing = await _db.StatusPageMonitors
            .Where(pm => pm.StatusPageId == statusPageId)
            .ToListAsync(ct);

        _db.StatusPageMonitors.RemoveRange(existing);

        var next = monitors.Select(m => new StatusPageMonitor(statusPageId, m.MonitorId, m.DisplayOrder));
        await _db.StatusPageMonitors.AddRangeAsync(next, ct);
    }
}

public sealed class AnalyticsRepository : IAnalyticsRepository
{
    private readonly PulseWatchDbContext _db;

    public AnalyticsRepository(PulseWatchDbContext db) => _db = db;

    public async Task<List<DailyUptimePoint>> GetMonitorDailyUptimeAsync(
        Guid monitorId,
        DateOnly startDateUtc,
        DateOnly endDateUtc,
        CancellationToken ct)
    {
        var persisted = await _db.DailyUptimeSummaries
            .Where(s => s.MonitorId == monitorId && s.DateUtc >= startDateUtc && s.DateUtc <= endDateUtc)
            .ToDictionaryAsync(s => s.DateUtc, ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var startUtc = startDateUtc.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var endExclusiveUtc = endDateUtc.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        // Compute live metrics for today (or any date missing from pre-aggregated rollups)
        var rawChecks = await _db.MonitorChecks
            .Where(c => c.MonitorId == monitorId && c.CheckedAtUtc >= startUtc && c.CheckedAtUtc < endExclusiveUtc)
            .Select(c => new { c.CheckedAtUtc, c.IsSuccess, c.ResponseTimeMs })
            .ToListAsync(ct);

        var rawIncidents = await _db.Incidents
            .Where(i => i.MonitorId == monitorId && i.StartedAtUtc >= startUtc && i.StartedAtUtc < endExclusiveUtc)
            .Select(i => new { i.StartedAtUtc, i.ResolvedAtUtc })
            .ToListAsync(ct);

        var checksByDay = rawChecks.GroupBy(c => DateOnly.FromDateTime(c.CheckedAtUtc))
            .ToDictionary(g => g.Key, g => g.ToList());

        var incidentsByDay = rawIncidents.GroupBy(i => DateOnly.FromDateTime(i.StartedAtUtc))
            .ToDictionary(g => g.Key, g => g.ToList());

        var now = DateTime.UtcNow;
        var points = new List<DailyUptimePoint>();

        for (var day = startDateUtc; day <= endDateUtc; day = day.AddDays(1))
        {
            if (day < today && persisted.TryGetValue(day, out var summary))
            {
                points.Add(new DailyUptimePoint(
                    summary.DateUtc,
                    summary.TotalChecks,
                    summary.SuccessfulChecks,
                    summary.UptimePercentage,
                    summary.AverageResponseTimeMs,
                    summary.IncidentCount,
                    summary.TotalDowntimeSeconds));
                continue;
            }

            checksByDay.TryGetValue(day, out var dayChecks);
            incidentsByDay.TryGetValue(day, out var dayIncidents);

            var total = dayChecks?.Count ?? 0;
            var success = dayChecks?.Count(c => c.IsSuccess) ?? 0;
            var avgMs = total > 0 ? Math.Round(dayChecks!.Average(c => c.ResponseTimeMs), 1) : 0.0;
            var uptimePct = total == 0 ? 100.0 : Math.Round((double)success / total * 100.0, 2);
            var incidentCount = dayIncidents?.Count ?? 0;
            var downtimeSec = dayIncidents?.Sum(i => Math.Max(0, (int)((i.ResolvedAtUtc ?? now) - i.StartedAtUtc).TotalSeconds)) ?? 0;

            points.Add(new DailyUptimePoint(day, total, success, uptimePct, avgMs, incidentCount, downtimeSec));
        }

        return points;
    }

    public async Task UpsertDailyRollupsForDateAsync(DateOnly dateUtc, CancellationToken ct)
    {
        var dayStartUtc = dateUtc.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var dayEndUtc = dayStartUtc.AddDays(1);
        var now = DateTime.UtcNow;

        var checkAggregates = await _db.MonitorChecks
            .Where(c => c.CheckedAtUtc >= dayStartUtc && c.CheckedAtUtc < dayEndUtc)
            .GroupBy(c => c.MonitorId)
            .Select(g => new
            {
                MonitorId = g.Key,
                TotalChecks = g.Count(),
                SuccessfulChecks = g.Count(c => c.IsSuccess),
                AverageResponseTimeMs = g.Average(c => (double)c.ResponseTimeMs)
            })
            .ToListAsync(ct);

        if (checkAggregates.Count == 0)
        {
            return;
        }

        var monitorIds = checkAggregates.Select(a => a.MonitorId).ToList();

        var incidents = await _db.Incidents
            .Where(i => monitorIds.Contains(i.MonitorId)
                && i.StartedAtUtc >= dayStartUtc
                && i.StartedAtUtc < dayEndUtc)
            .Select(i => new { i.MonitorId, i.StartedAtUtc, i.ResolvedAtUtc })
            .ToListAsync(ct);

        var incidentMap = incidents.GroupBy(i => i.MonitorId).ToDictionary(g => g.Key, g => g.ToList());

        var existingSummaries = await _db.DailyUptimeSummaries
            .Where(s => s.DateUtc == dateUtc && monitorIds.Contains(s.MonitorId))
            .ToDictionaryAsync(s => s.MonitorId, ct);

        foreach (var agg in checkAggregates)
        {
            incidentMap.TryGetValue(agg.MonitorId, out var monIncidents);
            var incidentCount = monIncidents?.Count ?? 0;
            var downtimeSec = monIncidents?.Sum(i =>
            {
                var end = i.ResolvedAtUtc ?? now;
                var clampedEnd = end < dayEndUtc ? end : dayEndUtc;
                return Math.Max(0, (int)(clampedEnd - i.StartedAtUtc).TotalSeconds);
            }) ?? 0;

            if (existingSummaries.TryGetValue(agg.MonitorId, out var existing))
            {
                existing.UpdateMetrics(
                    agg.TotalChecks,
                    agg.SuccessfulChecks,
                    agg.AverageResponseTimeMs,
                    incidentCount,
                    downtimeSec);
            }
            else
            {
                await _db.DailyUptimeSummaries.AddAsync(new DailyUptimeSummary(
                    agg.MonitorId,
                    dateUtc,
                    agg.TotalChecks,
                    agg.SuccessfulChecks,
                    agg.AverageResponseTimeMs,
                    incidentCount,
                    downtimeSec), ct);
            }
        }

        await _db.SaveChangesAsync(ct);
    }
}
