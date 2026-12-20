namespace PulseWatch.Domain.Entities;

public sealed class Client : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public string Name { get; private set; } = default!;
    public string ContactEmail { get; private set; } = default!;
    public string? CompanyUrl { get; private set; }
    public string? Notes { get; private set; }
    public bool IsActive { get; private set; } = true;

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
        MarkUpdated();
    }
}
