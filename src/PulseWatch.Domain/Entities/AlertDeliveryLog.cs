using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class AlertDeliveryLog : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid AlertChannelId { get; private set; }
    public Guid? MonitorId { get; private set; }
    public Guid? IncidentId { get; private set; }
    public AlertEventType EventType { get; private set; }
    public bool IsSuccess { get; private set; }
    public int AttemptCount { get; private set; }
    public int? HttpStatusCode { get; private set; }
    public string? ErrorMessage { get; private set; }
    public DateTime SentAtUtc { get; private set; }

    public AlertChannel AlertChannel { get; private set; } = default!;

    private AlertDeliveryLog() { }

    public AlertDeliveryLog(
        Guid workspaceId,
        Guid alertChannelId,
        Guid? monitorId,
        Guid? incidentId,
        AlertEventType eventType,
        bool isSuccess,
        int attemptCount,
        int? httpStatusCode,
        string? errorMessage,
        DateTime sentAtUtc)
    {
        WorkspaceId = workspaceId;
        AlertChannelId = alertChannelId;
        MonitorId = monitorId;
        IncidentId = incidentId;
        EventType = eventType;
        IsSuccess = isSuccess;
        AttemptCount = Math.Max(1, attemptCount);
        HttpStatusCode = httpStatusCode;
        ErrorMessage = string.IsNullOrWhiteSpace(errorMessage) ? null : errorMessage.Trim();
        SentAtUtc = sentAtUtc;
    }
}
