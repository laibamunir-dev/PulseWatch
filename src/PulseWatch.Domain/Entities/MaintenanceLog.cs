using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class MaintenanceLog : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid ClientId { get; private set; }
    public Guid? MonitorId { get; private set; }
    public Guid? IncidentId { get; private set; }
    public string Title { get; private set; } = default!;
    public MaintenanceCategory Category { get; private set; }
    public MaintenanceLogStatus Status { get; private set; } = MaintenanceLogStatus.Planned;
    public string Description { get; private set; } = default!;
    public string? WorkPerformed { get; private set; }
    public Guid? AssignedToUserId { get; private set; }
    public string? AssignedToName { get; private set; }
    public DateTime PerformedAtUtc { get; private set; }
    public DateTime? CompletedAtUtc { get; private set; }
    public int? TimeSpentMinutes { get; private set; }
    public bool VisibleToClient { get; private set; } = true;

    public Workspace Workspace { get; private set; } = default!;
    public Client Client { get; private set; } = default!;
    public MonitorTarget? Monitor { get; private set; }
    public Incident? Incident { get; private set; }

    private MaintenanceLog() { }

    public MaintenanceLog(
        Guid workspaceId,
        Guid clientId,
        string title,
        MaintenanceCategory category,
        string description,
        DateTime performedAtUtc,
        Guid? monitorId = null,
        Guid? incidentId = null,
        Guid? assignedToUserId = null,
        string? assignedToName = null,
        MaintenanceLogStatus status = MaintenanceLogStatus.Planned,
        string? workPerformed = null,
        int? timeSpentMinutes = null,
        bool visibleToClient = true)
    {
        WorkspaceId = workspaceId;
        ClientId = clientId;
        MonitorId = monitorId;
        IncidentId = incidentId;
        Title = title.Trim();
        Category = category;
        Description = description.Trim();
        PerformedAtUtc = performedAtUtc;
        AssignedToUserId = assignedToUserId;
        AssignedToName = string.IsNullOrWhiteSpace(assignedToName) ? null : assignedToName.Trim();
        Status = status;
        WorkPerformed = string.IsNullOrWhiteSpace(workPerformed) ? null : workPerformed.Trim();
        TimeSpentMinutes = timeSpentMinutes.HasValue ? Math.Max(0, timeSpentMinutes.Value) : null;
        VisibleToClient = visibleToClient;

        if (status == MaintenanceLogStatus.Completed)
        {
            CompletedAtUtc = performedAtUtc;
        }
    }

    public void Update(
        string title,
        MaintenanceCategory category,
        MaintenanceLogStatus status,
        string description,
        string? workPerformed,
        Guid? assignedToUserId,
        string? assignedToName,
        int? timeSpentMinutes,
        bool visibleToClient)
    {
        Title = title.Trim();
        Category = category;
        Status = status;
        Description = description.Trim();
        WorkPerformed = string.IsNullOrWhiteSpace(workPerformed) ? null : workPerformed.Trim();
        AssignedToUserId = assignedToUserId;
        AssignedToName = string.IsNullOrWhiteSpace(assignedToName) ? null : assignedToName.Trim();
        TimeSpentMinutes = timeSpentMinutes.HasValue ? Math.Max(0, timeSpentMinutes.Value) : null;
        VisibleToClient = visibleToClient;

        if (status == MaintenanceLogStatus.Completed && !CompletedAtUtc.HasValue)
        {
            CompletedAtUtc = DateTime.UtcNow;
        }
        else if (status != MaintenanceLogStatus.Completed)
        {
            CompletedAtUtc = null;
        }

        MarkUpdated();
    }

    public void Complete(string workPerformed, int? timeSpentMinutes, DateTime completedAtUtc)
    {
        Status = MaintenanceLogStatus.Completed;
        WorkPerformed = workPerformed.Trim();
        if (timeSpentMinutes.HasValue)
        {
            TimeSpentMinutes = Math.Max(0, timeSpentMinutes.Value);
        }
        CompletedAtUtc = completedAtUtc;
        MarkUpdated();
    }
}
