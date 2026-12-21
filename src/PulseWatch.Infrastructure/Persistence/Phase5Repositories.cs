using Microsoft.EntityFrameworkCore;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class DeploymentRepository : IDeploymentRepository
{
    private readonly PulseWatchDbContext _db;

    public DeploymentRepository(PulseWatchDbContext db) => _db = db;

    public Task<GitHubWebhookConfig?> GetWebhookConfigAsync(Guid monitorId, CancellationToken ct) =>
        _db.GitHubWebhookConfigs.FirstOrDefaultAsync(w => w.MonitorId == monitorId, ct);

    public Task<GitHubWebhookConfig?> GetWebhookConfigForWorkspaceAsync(Guid workspaceId, Guid monitorId, CancellationToken ct) =>
        _db.GitHubWebhookConfigs.FirstOrDefaultAsync(w => w.WorkspaceId == workspaceId && w.MonitorId == monitorId, ct);

    public Task AddWebhookConfigAsync(GitHubWebhookConfig config, CancellationToken ct) =>
        _db.GitHubWebhookConfigs.AddAsync(config, ct).AsTask();

    public Task AddDeploymentAsync(DeploymentEvent deployment, CancellationToken ct) =>
        _db.DeploymentEvents.AddAsync(deployment, ct).AsTask();

    public Task<List<DeploymentEvent>> GetDeploymentsByWorkspaceAsync(
        Guid workspaceId,
        Guid? monitorId,
        int take,
        CancellationToken ct)
    {
        var query = _db.DeploymentEvents
            .Include(d => d.Monitor)
            .Where(d => d.WorkspaceId == workspaceId);

        if (monitorId.HasValue)
        {
            query = query.Where(d => d.MonitorId == monitorId.Value);
        }

        return query
            .OrderByDescending(d => d.DeployedAtUtc)
            .Take(take)
            .ToListAsync(ct);
    }

    public Task<DeploymentEvent?> GetMostRecentDeploymentBeforeAsync(
        Guid monitorId,
        DateTime incidentStartedAtUtc,
        DateTime earliestAllowedUtc,
        CancellationToken ct) =>
        _db.DeploymentEvents
            .Where(d => d.MonitorId == monitorId
                && d.DeployedAtUtc <= incidentStartedAtUtc
                && d.DeployedAtUtc >= earliestAllowedUtc)
            .OrderByDescending(d => d.DeployedAtUtc)
            .FirstOrDefaultAsync(ct);
}

public sealed class ApiKeyRepository : IApiKeyRepository
{
    private readonly PulseWatchDbContext _db;

    public ApiKeyRepository(PulseWatchDbContext db) => _db = db;

    public Task<List<ApiKey>> GetByWorkspaceAsync(Guid workspaceId, CancellationToken ct) =>
        _db.ApiKeys
            .Where(k => k.WorkspaceId == workspaceId)
            .OrderByDescending(k => k.CreatedAtUtc)
            .ToListAsync(ct);

    public Task<ApiKey?> GetByIdAsync(Guid workspaceId, Guid apiKeyId, CancellationToken ct) =>
        _db.ApiKeys.FirstOrDefaultAsync(k => k.WorkspaceId == workspaceId && k.Id == apiKeyId, ct);

    public Task<ApiKey?> GetByHashAsync(string keyHash, CancellationToken ct) =>
        _db.ApiKeys.FirstOrDefaultAsync(k => k.KeyHash == keyHash, ct);

    public Task AddAsync(ApiKey apiKey, CancellationToken ct) =>
        _db.ApiKeys.AddAsync(apiKey, ct).AsTask();
}
