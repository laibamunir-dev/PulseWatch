using System.Text.Json;
using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.Deployments;

public sealed record GitHubWebhookConfigDto(
    Guid MonitorId,
    string RepositoryFullName,
    string? BranchFilter,
    string? EnvironmentFilter,
    string WebhookSecret,
    string WebhookEndpointPath,
    bool IsEnabled);

public sealed record DeploymentEventDto(
    Guid Id,
    Guid MonitorId,
    string MonitorName,
    string RepositoryFullName,
    string Environment,
    string CommitSha,
    string ShortSha,
    string? CommitMessage,
    string? AuthorName,
    string? Branch,
    string? DeploymentUrl,
    DeploymentSource Source,
    DateTime DeployedAtUtc);

public sealed record ConfigureGitHubWebhookCommand(
    Guid MonitorId,
    string RepositoryFullName,
    string? BranchFilter = null,
    string? EnvironmentFilter = null,
    bool IsEnabled = true) : IRequest<Result<GitHubWebhookConfigDto>>;

public sealed class ConfigureGitHubWebhookCommandValidator : AbstractValidator<ConfigureGitHubWebhookCommand>
{
    public ConfigureGitHubWebhookCommandValidator()
    {
        RuleFor(x => x.MonitorId).NotEmpty();
        RuleFor(x => x.RepositoryFullName)
            .NotEmpty()
            .MaximumLength(200)
            .Matches(@"^[^/\s]+/[^/\s]+$")
            .WithMessage("RepositoryFullName must be in 'owner/repo' format.");
        RuleFor(x => x.BranchFilter).MaximumLength(100);
        RuleFor(x => x.EnvironmentFilter).MaximumLength(64);
    }
}

public sealed class ConfigureGitHubWebhookCommandHandler
    : IRequestHandler<ConfigureGitHubWebhookCommand, Result<GitHubWebhookConfigDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IDeploymentRepository _deployments;
    private readonly IUnitOfWork _unitOfWork;

    public ConfigureGitHubWebhookCommandHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IDeploymentRepository deployments,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _deployments = deployments;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<GitHubWebhookConfigDto>> Handle(ConfigureGitHubWebhookCommand request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure<GitHubWebhookConfigDto>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        var existing = await _deployments.GetWebhookConfigForWorkspaceAsync(_currentUser.WorkspaceId, monitor.Id, ct);
        if (existing is null)
        {
            existing = new GitHubWebhookConfig(
                _currentUser.WorkspaceId,
                monitor.Id,
                request.RepositoryFullName,
                request.BranchFilter,
                request.EnvironmentFilter);

            await _deployments.AddWebhookConfigAsync(existing, ct);
        }
        else
        {
            existing.Update(request.RepositoryFullName, request.BranchFilter, request.EnvironmentFilter, request.IsEnabled);
        }

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new GitHubWebhookConfigDto(
            existing.MonitorId,
            existing.RepositoryFullName,
            existing.BranchFilter,
            existing.EnvironmentFilter,
            existing.WebhookSecret,
            $"/api/v1/webhooks/github/{existing.MonitorId}",
            existing.IsEnabled));
    }
}

public sealed record RecordManualDeploymentCommand(
    Guid MonitorId,
    string RepositoryFullName,
    string CommitSha,
    string Environment = "production",
    string? CommitMessage = null,
    string? AuthorName = null,
    string? Branch = null,
    string? DeploymentUrl = null,
    DateTime? DeployedAtUtc = null) : IRequest<Result<DeploymentEventDto>>;

public sealed class RecordManualDeploymentCommandValidator : AbstractValidator<RecordManualDeploymentCommand>
{
    public RecordManualDeploymentCommandValidator()
    {
        RuleFor(x => x.MonitorId).NotEmpty();
        RuleFor(x => x.RepositoryFullName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.CommitSha).NotEmpty().MinimumLength(7).MaximumLength(64);
        RuleFor(x => x.Environment).NotEmpty().MaximumLength(64);
        RuleFor(x => x.CommitMessage).MaximumLength(500);
        RuleFor(x => x.AuthorName).MaximumLength(120);
        RuleFor(x => x.Branch).MaximumLength(100);
        RuleFor(x => x.DeploymentUrl).MaximumLength(500);
    }
}

public sealed class RecordManualDeploymentCommandHandler
    : IRequestHandler<RecordManualDeploymentCommand, Result<DeploymentEventDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMonitorRepository _monitors;
    private readonly IDeploymentRepository _deployments;
    private readonly IUnitOfWork _unitOfWork;

    public RecordManualDeploymentCommandHandler(
        ICurrentUserService currentUser,
        IMonitorRepository monitors,
        IDeploymentRepository deployments,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _monitors = monitors;
        _deployments = deployments;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<DeploymentEventDto>> Handle(RecordManualDeploymentCommand request, CancellationToken ct)
    {
        var monitor = await _monitors.GetByIdAsync(_currentUser.WorkspaceId, request.MonitorId, ct);
        if (monitor is null)
        {
            return Result.Failure<DeploymentEventDto>(Error.NotFound("Monitor.NotFound", "Monitor was not found."));
        }

        var deployment = new DeploymentEvent(
            _currentUser.WorkspaceId,
            monitor.Id,
            request.RepositoryFullName,
            request.Environment,
            request.CommitSha,
            (request.DeployedAtUtc ?? DateTime.UtcNow).ToUniversalTime(),
            DeploymentSource.ManualApi,
            request.CommitMessage,
            request.AuthorName ?? _currentUser.FullName,
            request.Branch,
            request.DeploymentUrl);

        await _deployments.AddDeploymentAsync(deployment, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(ToDto(deployment, monitor.Name));
    }

    internal static DeploymentEventDto ToDto(DeploymentEvent d, string monitorName) => new(
        d.Id,
        d.MonitorId,
        monitorName,
        d.RepositoryFullName,
        d.Environment,
        d.CommitSha,
        d.ShortSha,
        d.CommitMessage,
        d.AuthorName,
        d.Branch,
        d.DeploymentUrl,
        d.Source,
        d.DeployedAtUtc);
}

public sealed record GetDeploymentsQuery(Guid? MonitorId = null, int Take = 50)
    : IRequest<Result<List<DeploymentEventDto>>>;

public sealed class GetDeploymentsQueryHandler : IRequestHandler<GetDeploymentsQuery, Result<List<DeploymentEventDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IDeploymentRepository _deployments;

    public GetDeploymentsQueryHandler(ICurrentUserService currentUser, IDeploymentRepository deployments)
    {
        _currentUser = currentUser;
        _deployments = deployments;
    }

    public async Task<Result<List<DeploymentEventDto>>> Handle(GetDeploymentsQuery request, CancellationToken ct)
    {
        var items = await _deployments.GetDeploymentsByWorkspaceAsync(
            _currentUser.WorkspaceId,
            request.MonitorId,
            Math.Clamp(request.Take, 1, 200),
            ct);

        return Result.Success(items.Select(d => RecordManualDeploymentCommandHandler.ToDto(d, d.Monitor?.Name ?? string.Empty)).ToList());
    }
}

public sealed record ProcessGitHubWebhookCommand(
    Guid MonitorId,
    string EventName,
    string? SignatureHeader,
    string RawPayload) : IRequest<Result<string>>;

public sealed class ProcessGitHubWebhookCommandHandler : IRequestHandler<ProcessGitHubWebhookCommand, Result<string>>
{
    private readonly IDeploymentRepository _deployments;
    private readonly IUnitOfWork _unitOfWork;

    public ProcessGitHubWebhookCommandHandler(IDeploymentRepository deployments, IUnitOfWork unitOfWork)
    {
        _deployments = deployments;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<string>> Handle(ProcessGitHubWebhookCommand request, CancellationToken ct)
    {
        var config = await _deployments.GetWebhookConfigAsync(request.MonitorId, ct);
        if (config is null || !config.IsEnabled)
        {
            return Result.Failure<string>(Error.NotFound("GitHubWebhook.NotFound", "GitHub webhook is not configured for this monitor."));
        }

        if (!config.VerifySignature(request.RawPayload, request.SignatureHeader))
        {
            return Result.Failure<string>(Error.Unauthorized("GitHubWebhook.InvalidSignature", "Invalid X-Hub-Signature-256 signature."));
        }

        if (string.Equals(request.EventName, "ping", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Success("Pong — GitHub webhook verified.");
        }

        using var doc = JsonDocument.Parse(request.RawPayload);
        var root = doc.RootElement;

        var repoName = root.TryGetProperty("repository", out var repoEl) && repoEl.TryGetProperty("full_name", out var fnEl)
            ? fnEl.GetString() ?? config.RepositoryFullName
            : config.RepositoryFullName;

        if (string.Equals(request.EventName, "deployment_status", StringComparison.OrdinalIgnoreCase))
        {
            var state = root.TryGetProperty("deployment_status", out var statusEl) && statusEl.TryGetProperty("state", out var stEl)
                ? stEl.GetString()
                : null;

            if (!string.Equals(state, "success", StringComparison.OrdinalIgnoreCase))
            {
                return Result.Success($"Ignored deployment_status with state '{state}'.");
            }

            var deploymentEl = root.GetProperty("deployment");
            var env = deploymentEl.TryGetProperty("environment", out var envEl) ? envEl.GetString() ?? "production" : "production";

            if (!string.IsNullOrWhiteSpace(config.EnvironmentFilter)
                && !string.Equals(config.EnvironmentFilter, env, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Success($"Ignored deployment for environment '{env}'.");
            }

            var sha = deploymentEl.TryGetProperty("sha", out var shaEl) ? shaEl.GetString() ?? "unknown" : "unknown";
            var branch = deploymentEl.TryGetProperty("ref", out var refEl) ? refEl.GetString() : null;
            var description = deploymentEl.TryGetProperty("description", out var descEl) ? descEl.GetString() : null;
            var author = deploymentEl.TryGetProperty("creator", out var creatorEl) && creatorEl.TryGetProperty("login", out var loginEl)
                ? loginEl.GetString()
                : null;
            var targetUrl = statusEl.TryGetProperty("target_url", out var urlEl) ? urlEl.GetString() : null;

            var entity = new DeploymentEvent(
                config.WorkspaceId,
                config.MonitorId,
                repoName,
                env,
                sha,
                DateTime.UtcNow,
                DeploymentSource.GitHubWebhook,
                description,
                author,
                branch,
                targetUrl);

            await _deployments.AddDeploymentAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success($"Recorded GitHub deployment {entity.ShortSha} ({env}).");
        }

        if (string.Equals(request.EventName, "push", StringComparison.OrdinalIgnoreCase))
        {
            var gitRef = root.TryGetProperty("ref", out var refEl) ? refEl.GetString() ?? string.Empty : string.Empty;
            var branch = gitRef.StartsWith("refs/heads/", StringComparison.OrdinalIgnoreCase)
                ? gitRef["refs/heads/".Length..]
                : gitRef;

            if (!string.IsNullOrWhiteSpace(config.BranchFilter)
                && !string.Equals(config.BranchFilter, branch, StringComparison.OrdinalIgnoreCase))
            {
                return Result.Success($"Ignored push to branch '{branch}'.");
            }

            var sha = root.TryGetProperty("after", out var afterEl) ? afterEl.GetString() ?? "unknown" : "unknown";
            string? message = null;
            string? author = null;
            string? commitUrl = null;

            if (root.TryGetProperty("head_commit", out var headEl) && headEl.ValueKind == JsonValueKind.Object)
            {
                if (headEl.TryGetProperty("message", out var msgEl)) message = msgEl.GetString();
                if (headEl.TryGetProperty("url", out var urlEl)) commitUrl = urlEl.GetString();
                if (headEl.TryGetProperty("author", out var authEl) && authEl.TryGetProperty("name", out var nameEl))
                {
                    author = nameEl.GetString();
                }
            }

            var entity = new DeploymentEvent(
                config.WorkspaceId,
                config.MonitorId,
                repoName,
                config.EnvironmentFilter ?? "production",
                sha,
                DateTime.UtcNow,
                DeploymentSource.GitHubWebhook,
                message,
                author,
                branch,
                commitUrl);

            await _deployments.AddDeploymentAsync(entity, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            return Result.Success($"Recorded GitHub push deployment {entity.ShortSha} on '{branch}'.");
        }

        return Result.Success($"Ignored unsupported GitHub event '{request.EventName}'.");
    }
}
