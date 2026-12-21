using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class IncidentTimelineEvent : BaseEntity
{
    public Guid IncidentId { get; private set; }
    public IncidentEventType EventType { get; private set; }
    public string Message { get; private set; } = default!;
    public Guid? ActorUserId { get; private set; }
    public string ActorName { get; private set; } = default!;
    public DateTime OccurredAtUtc { get; private set; }

    public Incident Incident { get; private set; } = default!;

    private IncidentTimelineEvent() { }

    public IncidentTimelineEvent(
        Guid incidentId,
        IncidentEventType eventType,
        string message,
        Guid? actorUserId,
        string actorName,
        DateTime occurredAtUtc)
    {
        IncidentId = incidentId;
        EventType = eventType;
        Message = message.Trim();
        ActorUserId = actorUserId;
        ActorName = string.IsNullOrWhiteSpace(actorName) ? "System" : actorName.Trim();
        OccurredAtUtc = occurredAtUtc;
    }
}
