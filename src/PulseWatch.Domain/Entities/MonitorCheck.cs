using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class MonitorCheck : BaseEntity
{
    public Guid MonitorId { get; private set; }
    public bool IsSuccess { get; private set; }
    public int? StatusCode { get; private set; }
    public int ResponseTimeMs { get; private set; }
    public FailureType FailureType { get; private set; }
    public string? DiagnosticMessage { get; private set; }
    public DateTime? SslExpiresAtUtc { get; private set; }
    public DateTime CheckedAtUtc { get; private set; }

    public MonitorTarget Monitor { get; private set; } = default!;

    private MonitorCheck() { }

    public MonitorCheck(
        Guid monitorId,
        bool isSuccess,
        int? statusCode,
        int responseTimeMs,
        FailureType failureType,
        string? diagnosticMessage,
        DateTime? sslExpiresAtUtc,
        DateTime checkedAtUtc)
    {
        MonitorId = monitorId;
        IsSuccess = isSuccess;
        StatusCode = statusCode;
        ResponseTimeMs = responseTimeMs;
        FailureType = failureType;
        DiagnosticMessage = diagnosticMessage;
        SslExpiresAtUtc = sslExpiresAtUtc;
        CheckedAtUtc = checkedAtUtc;
    }
}
