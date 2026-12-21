using System.Security.Cryptography;
using System.Text;

namespace PulseWatch.Domain.Entities;

public sealed class ApiKey : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public string Name { get; private set; } = default!;
    public string KeyPrefix { get; private set; } = default!;
    public string KeyHash { get; private set; } = default!;
    public string Scopes { get; private set; } = "read,write,deployments";
    public DateTime? ExpiresAtUtc { get; private set; }
    public DateTime? LastUsedAtUtc { get; private set; }
    public bool IsRevoked { get; private set; }

    public Workspace Workspace { get; private set; } = default!;

    private ApiKey() { }

    private ApiKey(
        Guid workspaceId,
        Guid createdByUserId,
        string name,
        string keyPrefix,
        string keyHash,
        string scopes,
        DateTime? expiresAtUtc)
    {
        WorkspaceId = workspaceId;
        CreatedByUserId = createdByUserId;
        Name = name.Trim();
        KeyPrefix = keyPrefix;
        KeyHash = keyHash;
        Scopes = string.IsNullOrWhiteSpace(scopes) ? "read,write,deployments" : scopes.Trim().ToLowerInvariant();
        ExpiresAtUtc = expiresAtUtc;
    }

    public static (ApiKey Entity, string PlaintextKey) Create(
        Guid workspaceId,
        Guid createdByUserId,
        string name,
        string scopes = "read,write,deployments",
        DateTime? expiresAtUtc = null)
    {
        var secretPart = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var plaintext = $"pw_live_{secretPart}";
        var prefix = plaintext[..16];
        var hash = HashKey(plaintext);

        var entity = new ApiKey(workspaceId, createdByUserId, name, prefix, hash, scopes, expiresAtUtc);
        return (entity, plaintext);
    }

    public static string HashKey(string plaintextKey)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plaintextKey.Trim()));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }

    public bool IsActiveAt(DateTime utcNow) =>
        !IsRevoked && (!ExpiresAtUtc.HasValue || ExpiresAtUtc.Value > utcNow);

    public void RecordUsage(DateTime utcNow)
    {
        LastUsedAtUtc = utcNow;
    }

    public void Revoke()
    {
        IsRevoked = true;
        MarkUpdated();
    }
}
