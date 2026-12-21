using System.Security.Cryptography;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class StatusPage : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid? ClientId { get; private set; }
    public string Title { get; private set; } = default!;
    public string Slug { get; private set; } = default!;
    public string? Description { get; private set; }
    public string? LogoUrl { get; private set; }
    public string BrandColorHex { get; private set; } = "#2563EB";
    public string? CustomDomain { get; private set; }
    public bool IsPublic { get; private set; } = true;
    public string? AccessToken { get; private set; }
    public bool IsEnabled { get; private set; } = true;

    public Workspace Workspace { get; private set; } = default!;
    public Client? Client { get; private set; }
    public ICollection<StatusPageMonitor> Monitors { get; private set; } = new List<StatusPageMonitor>();

    private StatusPage() { }

    public StatusPage(
        Guid workspaceId,
        Guid? clientId,
        string title,
        string slug,
        string? description = null,
        string? logoUrl = null,
        string? brandColorHex = null,
        string? customDomain = null,
        bool isPublic = true)
    {
        WorkspaceId = workspaceId;
        ClientId = clientId;
        Title = title.Trim();
        Slug = NormalizeSlug(slug);
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        LogoUrl = string.IsNullOrWhiteSpace(logoUrl) ? null : logoUrl.Trim();
        BrandColorHex = string.IsNullOrWhiteSpace(brandColorHex) ? "#2563EB" : brandColorHex.Trim();
        CustomDomain = string.IsNullOrWhiteSpace(customDomain) ? null : customDomain.Trim().ToLowerInvariant();
        IsPublic = isPublic;
        AccessToken = isPublic ? null : GenerateAccessToken();
    }

    public void Update(
        string title,
        string? description,
        string? logoUrl,
        string? brandColorHex,
        string? customDomain,
        bool isPublic,
        bool isEnabled)
    {
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        LogoUrl = string.IsNullOrWhiteSpace(logoUrl) ? null : logoUrl.Trim();
        BrandColorHex = string.IsNullOrWhiteSpace(brandColorHex) ? "#2563EB" : brandColorHex.Trim();
        CustomDomain = string.IsNullOrWhiteSpace(customDomain) ? null : customDomain.Trim().ToLowerInvariant();
        IsEnabled = isEnabled;

        if (IsPublic && !isPublic && string.IsNullOrWhiteSpace(AccessToken))
        {
            AccessToken = GenerateAccessToken();
        }

        IsPublic = isPublic;
        MarkUpdated();
    }

    public string RegenerateAccessToken()
    {
        AccessToken = GenerateAccessToken();
        MarkUpdated();
        return AccessToken;
    }

    public bool CanAccess(string? providedToken)
    {
        if (!IsEnabled)
        {
            return false;
        }

        if (IsPublic)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(AccessToken) || string.IsNullOrWhiteSpace(providedToken))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            System.Text.Encoding.UTF8.GetBytes(AccessToken),
            System.Text.Encoding.UTF8.GetBytes(providedToken.Trim()));
    }

    public static StatusPageOverallState ComputeOverallState(IEnumerable<MonitorStatus> statuses)
    {
        var list = statuses.Where(s => s != MonitorStatus.Paused).ToList();
        if (list.Count == 0)
        {
            return StatusPageOverallState.Operational;
        }

        if (list.Any(s => s == MonitorStatus.Down))
        {
            return StatusPageOverallState.MajorOutage;
        }

        if (list.Any(s => s == MonitorStatus.Degraded))
        {
            return StatusPageOverallState.Degraded;
        }

        return StatusPageOverallState.Operational;
    }

    public static string NormalizeSlug(string rawSlug)
    {
        var clean = System.Text.RegularExpressions.Regex
            .Replace(rawSlug.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-")
            .Trim('-');
        return string.IsNullOrWhiteSpace(clean) ? $"status-{Guid.NewGuid().ToString("N")[..8]}" : clean;
    }

    private static string GenerateAccessToken() =>
        Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
}

public sealed class StatusPageMonitor
{
    public Guid StatusPageId { get; private set; }
    public Guid MonitorId { get; private set; }
    public int DisplayOrder { get; private set; }

    public StatusPage StatusPage { get; private set; } = default!;
    public MonitorTarget Monitor { get; private set; } = default!;

    private StatusPageMonitor() { }

    public StatusPageMonitor(Guid statusPageId, Guid monitorId, int displayOrder)
    {
        StatusPageId = statusPageId;
        MonitorId = monitorId;
        DisplayOrder = displayOrder;
    }
}
