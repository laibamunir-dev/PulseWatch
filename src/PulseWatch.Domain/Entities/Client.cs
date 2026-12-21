using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PulseWatch.Domain.Entities;

public sealed class Client : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public string Name { get; private set; } = default!;
    public string ContactEmail { get; private set; } = default!;
    public string? CompanyUrl { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; } = true;

    public bool IsPortalEnabled { get; private set; }
    public string? PortalSlug { get; private set; }
    public string? PortalAccessToken { get; private set; }

    public Workspace Workspace { get; private set; } = default!;
    public ICollection<MonitorTarget> Monitors { get; private set; } = new List<MonitorTarget>();

    private Client() { }

    public Client(Guid workspaceId, string name, string contactEmail, string? companyUrl = null, string? notes = null)
    {
        WorkspaceId = workspaceId;
        Name = name.Trim();
        ContactEmail = contactEmail.Trim();
        CompanyUrl = companyUrl?.Trim();
        Notes = notes?.Trim();
    }

    public void Update(string name, string contactEmail, string? companyUrl, string? notes)
    {
        Name = name.Trim();
        ContactEmail = contactEmail.Trim();
        CompanyUrl = companyUrl?.Trim();
        Notes = notes?.Trim();
        MarkUpdated();
    }

    public void Deactivate()
    {
        IsActive = false;
        IsPortalEnabled = false;
        MarkUpdated();
    }

    public void EnablePortal(string? preferredSlug = null)
    {
        IsPortalEnabled = true;
        if (string.IsNullOrWhiteSpace(PortalSlug) || !string.IsNullOrWhiteSpace(preferredSlug))
        {
            PortalSlug = NormalizePortalSlug(string.IsNullOrWhiteSpace(preferredSlug) ? Name : preferredSlug);
        }

        if (string.IsNullOrWhiteSpace(PortalAccessToken))
        {
            PortalAccessToken = GeneratePortalToken();
        }

        MarkUpdated();
    }

    public string RegeneratePortalToken()
    {
        PortalAccessToken = GeneratePortalToken();
        MarkUpdated();
        return PortalAccessToken;
    }

    public void DisablePortal()
    {
        IsPortalEnabled = false;
        MarkUpdated();
    }

    public bool CanAccessPortal(string? providedToken)
    {
        if (!IsActive || !IsPortalEnabled || string.IsNullOrWhiteSpace(PortalAccessToken) || string.IsNullOrWhiteSpace(providedToken))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(PortalAccessToken),
            Encoding.UTF8.GetBytes(providedToken.Trim()));
    }

    public static string NormalizePortalSlug(string raw)
    {
        var clean = Regex.Replace(raw.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        return string.IsNullOrWhiteSpace(clean) ? $"client-{Guid.NewGuid().ToString("N")[..8]}" : clean;
    }

    private static string GeneratePortalToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
}
