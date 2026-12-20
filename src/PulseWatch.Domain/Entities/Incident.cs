using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class Incident : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid MonitorId { get; private set; }
    public IncidentStatus Status { get; private set; } = IncidentStatus.Open;
    public FailureType FailureType { get; private set; }
    public string DiagnosticSummary { get; private set; } = default!;
    public string SuggestedAction { get; private set; } = default!;
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }

    public MonitorTarget Monitor { get; private set; } = default!;

    private Incident() { }

    public Incident(
        Guid workspaceId,
        Guid monitorId,
        FailureType failureType,
        string diagnosticSummary,
        string suggestedAction,
        DateTime startedAtUtc)
    {
        WorkspaceId = workspaceId;
        MonitorId = monitorId;
        FailureType = failureType;
        DiagnosticSummary = diagnosticSummary;
        SuggestedAction = suggestedAction;
        StartedAtUtc = startedAtUtc;
    }

    public void MarkInvestigating()
    {
        if (Status == IncidentStatus.Open)
        {
            Status = IncidentStatus.Investigating;
            MarkUpdated();
        }
    }

    public void Resolve(DateTime resolvedAtUtc)
    {
        Status = IncidentStatus.Resolved;
        ResolvedAtUtc = resolvedAtUtc;
        MarkUpdated();
    }
}
