using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class Incident : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid MonitorId { get; private set; }
    public IncidentStatus Status { get; private set; } = IncidentStatus.Open;
    public FailureType FailureType { get; private set; }
    public int? HttpStatusCode { get; private set; }
    public int? ResponseTimeMs { get; private set; }
    public DateTime? PreviousSuccessfulCheckAtUtc { get; private set; }
    public string DiagnosticSummary { get; private set; } = default!;
    public string SuggestedAction { get; private set; } = default!;
    public Guid? AssignedToUserId { get; private set; }
    public string? AssignedToName { get; private set; }
    public string? ResolutionNote { get; private set; }
    public Guid? CorrelatedDeploymentId { get; private set; }
    public string? DeploymentCorrelationSummary { get; private set; }
    public DateTime StartedAtUtc { get; private set; }
    public DateTime? ResolvedAtUtc { get; private set; }

    public MonitorTarget Monitor { get; private set; } = default!;
    public DeploymentEvent? CorrelatedDeployment { get; private set; }
    public ICollection<IncidentTimelineEvent> TimelineEvents { get; private set; } = new List<IncidentTimelineEvent>();

    private Incident() { }

    public Incident(
        Guid workspaceId,
        Guid monitorId,
        FailureType failureType,
        string diagnosticSummary,
        string suggestedAction,
        DateTime startedAtUtc,
        int? httpStatusCode = null,
        int? responseTimeMs = null,
        DateTime? previousSuccessfulCheckAtUtc = null)
    {
        WorkspaceId = workspaceId;
        MonitorId = monitorId;
        FailureType = failureType;
        DiagnosticSummary = diagnosticSummary;
        SuggestedAction = suggestedAction;
        StartedAtUtc = startedAtUtc;
        HttpStatusCode = httpStatusCode;
        ResponseTimeMs = responseTimeMs;
        PreviousSuccessfulCheckAtUtc = previousSuccessfulCheckAtUtc;

        TimelineEvents.Add(new IncidentTimelineEvent(
            Id,
            IncidentEventType.Opened,
            $"Incident opened automatically: {diagnosticSummary}",
            actorUserId: null,
            actorName: "PulseWatch Worker",
            occurredAtUtc: startedAtUtc));
    }

    public int GetDurationSeconds(DateTime utcNow)
    {
        var end = ResolvedAtUtc ?? utcNow;
        return Math.Max(0, (int)(end - StartedAtUtc).TotalSeconds);
    }

    public IncidentTimelineEvent AssignTo(
        Guid? assigneeUserId,
        string? assigneeName,
        Guid actorUserId,
        string actorName,
        DateTime occurredAtUtc)
    {
        AssignedToUserId = assigneeUserId;
        AssignedToName = string.IsNullOrWhiteSpace(assigneeName) ? null : assigneeName.Trim();

        var message = AssignedToUserId.HasValue
            ? $"Assigned incident to {AssignedToName}."
            : "Unassigned incident.";

        var timelineEvent = new IncidentTimelineEvent(
            Id,
            IncidentEventType.Assigned,
            message,
            actorUserId,
            actorName,
            occurredAtUtc);

        TimelineEvents.Add(timelineEvent);
        MarkUpdated();
        return timelineEvent;
    }

    public (bool Changed, IncidentTimelineEvent? Event) UpdateStatus(
        IncidentStatus newStatus,
        string? note,
        Guid actorUserId,
        string actorName,
        DateTime occurredAtUtc)
    {
        if (Status == IncidentStatus.Resolved)
        {
            return (false, null);
        }

        if (Status == newStatus)
        {
            return (false, null);
        }

        var previous = Status;
        Status = newStatus;

        IncidentEventType eventType;
        string message;

        if (newStatus == IncidentStatus.Resolved)
        {
            ResolvedAtUtc = occurredAtUtc;
            ResolutionNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
            eventType = IncidentEventType.ManuallyResolved;
            message = string.IsNullOrWhiteSpace(ResolutionNote)
                ? $"Status changed from {previous} to Resolved."
                : $"Manually resolved: {ResolutionNote}";
        }
        else
        {
            eventType = IncidentEventType.StatusChanged;
            message = string.IsNullOrWhiteSpace(note)
                ? $"Status changed from {previous} to {newStatus}."
                : $"Status changed from {previous} to {newStatus}: {note.Trim()}";
        }

        var timelineEvent = new IncidentTimelineEvent(
            Id,
            eventType,
            message,
            actorUserId,
            actorName,
            occurredAtUtc);

        TimelineEvents.Add(timelineEvent);
        MarkUpdated();
        return (true, timelineEvent);
    }

    public IncidentTimelineEvent AddNote(string note, Guid actorUserId, string actorName, DateTime occurredAtUtc)
    {
        var timelineEvent = new IncidentTimelineEvent(
            Id,
            IncidentEventType.NoteAdded,
            note.Trim(),
            actorUserId,
            actorName,
            occurredAtUtc);

        TimelineEvents.Add(timelineEvent);
        MarkUpdated();
        return timelineEvent;
    }

    public IncidentTimelineEvent AutoResolve(DateTime resolvedAtUtc, int? responseTimeMs = null)
    {
        Status = IncidentStatus.Resolved;
        ResolvedAtUtc = resolvedAtUtc;
        ResolutionNote = "Service recovered automatically.";

        var message = responseTimeMs.HasValue
            ? $"Monitor recovered automatically (response time: {responseTimeMs.Value} ms)."
            : "Monitor recovered automatically.";

        var timelineEvent = new IncidentTimelineEvent(
            Id,
            IncidentEventType.AutoResolved,
            message,
            actorUserId: null,
            actorName: "PulseWatch Worker",
            occurredAtUtc: resolvedAtUtc);

        TimelineEvents.Add(timelineEvent);
        MarkUpdated();
        return timelineEvent;
    }

    public IncidentTimelineEvent AttachCorrelatedDeployment(
        Guid deploymentId,
        string correlationSummary,
        DateTime occurredAtUtc)
    {
        CorrelatedDeploymentId = deploymentId;
        DeploymentCorrelationSummary = correlationSummary.Trim();

        var timelineEvent = new IncidentTimelineEvent(
            Id,
            IncidentEventType.DeploymentCorrelated,
            DeploymentCorrelationSummary,
            actorUserId: null,
            actorName: "PulseWatch Intelligence",
            occurredAtUtc: occurredAtUtc);

        TimelineEvents.Add(timelineEvent);
        MarkUpdated();
        return timelineEvent;
    }

    public void Resolve(DateTime resolvedAtUtc) => AutoResolve(resolvedAtUtc);
}
