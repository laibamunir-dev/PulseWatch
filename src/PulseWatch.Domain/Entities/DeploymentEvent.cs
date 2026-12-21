using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class DeploymentEvent : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid MonitorId { get; private set; }
    public string RepositoryFullName { get; private set; } = default!;
    public string Environment { get; private set; } = "production";
    public string CommitSha { get; private set; } = default!;
    public string? CommitMessage { get; private set; }
    public string? AuthorName { get; private set; }
    public string? Branch { get; private set; }
    public string? DeploymentUrl { get; private set; }
    public DeploymentSource Source { get; private set; } = DeploymentSource.GitHubWebhook;
    public DateTime DeployedAtUtc { get; private set; }

    public MonitorTarget Monitor { get; private set; } = default!;

    private DeploymentEvent() { }

    public DeploymentEvent(
        Guid workspaceId,
        Guid monitorId,
        string repositoryFullName,
        string environment,
        string commitSha,
        DateTime deployedAtUtc,
        DeploymentSource source = DeploymentSource.GitHubWebhook,
        string? commitMessage = null,
        string? authorName = null,
        string? branch = null,
        string? deploymentUrl = null)
    {
        WorkspaceId = workspaceId;
        MonitorId = monitorId;
        RepositoryFullName = repositoryFullName.Trim();
        Environment = string.IsNullOrWhiteSpace(environment) ? "production" : environment.Trim().ToLowerInvariant();
        CommitSha = commitSha.Trim();
        DeployedAtUtc = deployedAtUtc;
        Source = source;
        CommitMessage = string.IsNullOrWhiteSpace(commitMessage) ? null : commitMessage.Trim();
        AuthorName = string.IsNullOrWhiteSpace(authorName) ? null : authorName.Trim();
        Branch = string.IsNullOrWhiteSpace(branch) ? null : branch.Trim();
        DeploymentUrl = string.IsNullOrWhiteSpace(deploymentUrl) ? null : deploymentUrl.Trim();
    }

    public string ShortSha => CommitSha.Length > 7 ? CommitSha[..7] : CommitSha;
}
