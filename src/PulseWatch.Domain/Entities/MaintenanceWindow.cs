using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class MaintenanceWindow : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid? ClientId { get; private set; }
    public Guid? MonitorId { get; private set; }
    public MaintenanceScope Scope { get; private set; }
    public string Title { get; private set; } = default!;
    public string? Description { get; private set; }
    public DateTime StartsAtUtc { get; private set; }
    public DateTime EndsAtUtc { get; private set; }
    public Guid CreatedByUserId { get; private set; }
    public bool IsCancelled { get; private set; }

    public Workspace Workspace { get; private set; } = default!;
    public Client? Client { get; private set; }
    public MonitorTarget? Monitor { get; private set; }

    private MaintenanceWindow() { }

    public MaintenanceWindow(
        Guid workspaceId,
        Guid? clientId,
        Guid? monitorId,
        string title,
        string? description,
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        Guid createdByUserId)
    {
        if (endsAtUtc <= startsAtUtc)
        {
            throw new ArgumentException("Maintenance window end time must be after start time.");
        }

        WorkspaceId = workspaceId;
        ClientId = clientId;
        MonitorId = monitorId;
        Scope = monitorId.HasValue
            ? MaintenanceScope.Monitor
            : clientId.HasValue
                ? MaintenanceScope.Client
                : MaintenanceScope.Workspace;
        Title = title.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        StartsAtUtc = startsAtUtc;
        EndsAtUtc = endsAtUtc;
        CreatedByUserId = createdByUserId;
    }

    public bool IsActiveAt(DateTime utcNow) =>
        !IsCancelled && utcNow >= StartsAtUtc && utcNow <= EndsAtUtc;

    public bool AppliesTo(Guid workspaceId, Guid clientId, Guid monitorId)
    {
        if (WorkspaceId != workspaceId)
        {
            return false;
        }

        return Scope switch
        {
            MaintenanceScope.Workspace => true,
            MaintenanceScope.Client => ClientId == clientId,
            MaintenanceScope.Monitor => MonitorId == monitorId,
            _ => false
        };
    }

    public void Cancel()
    {
        IsCancelled = true;
        MarkUpdated();
    }
}
