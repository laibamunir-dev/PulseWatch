using System.Security.Cryptography;
using System.Text;

namespace PulseWatch.Domain.Entities;

public sealed class GitHubWebhookConfig : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid MonitorId { get; private set; }
    public string RepositoryFullName { get; private set; } = default!;
    public string? BranchFilter { get; private set; }
    public string? EnvironmentFilter { get; private set; }
    public string WebhookSecret { get; private set; } = default!;
    public bool IsEnabled { get; private set; } = true;

    public MonitorTarget Monitor { get; private set; } = default!;

    private GitHubWebhookConfig() { }

    public GitHubWebhookConfig(
        Guid workspaceId,
        Guid monitorId,
        string repositoryFullName,
        string? branchFilter = null,
        string? environmentFilter = null)
    {
        WorkspaceId = workspaceId;
        MonitorId = monitorId;
        RepositoryFullName = repositoryFullName.Trim();
        BranchFilter = string.IsNullOrWhiteSpace(branchFilter) ? null : branchFilter.Trim();
        EnvironmentFilter = string.IsNullOrWhiteSpace(environmentFilter) ? null : environmentFilter.Trim().ToLowerInvariant();
        WebhookSecret = GenerateSecret();
    }

    public void Update(string repositoryFullName, string? branchFilter, string? environmentFilter, bool isEnabled)
    {
        RepositoryFullName = repositoryFullName.Trim();
        BranchFilter = string.IsNullOrWhiteSpace(branchFilter) ? null : branchFilter.Trim();
        EnvironmentFilter = string.IsNullOrWhiteSpace(environmentFilter) ? null : environmentFilter.Trim().ToLowerInvariant();
        IsEnabled = isEnabled;
        MarkUpdated();
    }

    public string RotateSecret()
    {
        WebhookSecret = GenerateSecret();
        MarkUpdated();
        return WebhookSecret;
    }

    public bool VerifySignature(string rawPayload, string? signatureHeader)
    {
        if (string.IsNullOrWhiteSpace(signatureHeader) || !signatureHeader.StartsWith("sha256=", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var expectedHex = ComputeSignatureHex(rawPayload, WebhookSecret);
        var providedHex = signatureHeader["sha256=".Length..].Trim().ToLowerInvariant();

        var expectedBytes = Encoding.UTF8.GetBytes(expectedHex);
        var providedBytes = Encoding.UTF8.GetBytes(providedHex);

        return expectedBytes.Length == providedBytes.Length
            && CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    public static string ComputeSignatureHex(string rawPayload, string secret)
    {
        var hash = HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(rawPayload));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string GenerateSecret() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
}
