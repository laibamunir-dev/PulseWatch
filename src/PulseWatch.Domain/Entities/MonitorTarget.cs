using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public readonly record struct MonitorTransitionResult(
    bool ShouldOpenIncident,
    bool ShouldResolveIncident,
    MonitorStatus PreviousStatus,
    MonitorStatus NewStatus);

public sealed class MonitorTarget : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid ClientId { get; private set; }
    public string Name { get; private set; } = default!;
    public string Url { get; private set; } = default!;
    public MonitorType MonitorType { get; private set; }
    public string HttpMethod { get; private set; } = "GET";
    public int ExpectedStatusCode { get; private set; } = 200;
    public string? ExpectedKeyword { get; private set; }
    public int IntervalSeconds { get; private set; } = 60;
    public int TimeoutSeconds { get; private set; } = 10;
    public int FailureThreshold { get; private set; } = 2;
    public double SlaTargetPercent { get; private set; } = 99.9;

    public int ConsecutiveFailures { get; private set; }
    public MonitorStatus CurrentStatus { get; private set; } = MonitorStatus.Pending;
    public bool IsPaused { get; private set; }
    public DateTime? LastCheckedAtUtc { get; private set; }
    public DateTime NextCheckAtUtc { get; private set; } = DateTime.UtcNow;
    public DateTime? SslExpiresAtUtc { get; private set; }
    public DateTime? SslValidFromUtc { get; private set; }
    public string? SslIssuer { get; private set; }
    public string? SslSubject { get; private set; }
    public bool? SslIsValid { get; private set; }
    public string? SslError { get; private set; }
    public DateTime? LastSslCheckedAtUtc { get; private set; }

    public Workspace Workspace { get; private set; } = default!;
    public Client Client { get; private set; } = default!;
    public ICollection<MonitorCheck> Checks { get; private set; } = new List<MonitorCheck>();
    public ICollection<Incident> Incidents { get; private set; } = new List<Incident>();

    private MonitorTarget() { }

    public MonitorTarget(
        Guid workspaceId,
        Guid clientId,
        string name,
        string url,
        MonitorType monitorType,
        string httpMethod = "GET",
        int expectedStatusCode = 200,
        string? expectedKeyword = null,
        int intervalSeconds = 60,
        int timeoutSeconds = 10,
        int failureThreshold = 2)
    {
        WorkspaceId = workspaceId;
        ClientId = clientId;
        Name = name.Trim();
        Url = url.Trim();
        MonitorType = monitorType;
        HttpMethod = string.IsNullOrWhiteSpace(httpMethod) ? "GET" : httpMethod.Trim().ToUpperInvariant();
        ExpectedStatusCode = expectedStatusCode;
        ExpectedKeyword = string.IsNullOrWhiteSpace(expectedKeyword) ? null : expectedKeyword.Trim();
        IntervalSeconds = Math.Clamp(intervalSeconds, 30, 3600);
        TimeoutSeconds = Math.Clamp(timeoutSeconds, 2, 30);
        FailureThreshold = Math.Clamp(failureThreshold, 1, 5);
        NextCheckAtUtc = DateTime.UtcNow;
    }

    public MonitorTransitionResult RecordCheckResult(
        bool isSuccess,
        DateTime checkedAtUtc,
        DateTime? sslExpiresAtUtc)
    {
        var previousStatus = CurrentStatus;
        LastCheckedAtUtc = checkedAtUtc;

        if (sslExpiresAtUtc.HasValue)
        {
            SslExpiresAtUtc = sslExpiresAtUtc;
        }

        var shouldOpenIncident = false;
        var shouldResolveIncident = false;

        if (isSuccess)
        {
            var wasDown = previousStatus == MonitorStatus.Down;
            ConsecutiveFailures = 0;
            CurrentStatus = MonitorStatus.Up;
            NextCheckAtUtc = checkedAtUtc.AddSeconds(IntervalSeconds);
            shouldResolveIncident = wasDown;
        }
        else
        {
            ConsecutiveFailures++;

            if (ConsecutiveFailures >= FailureThreshold)
            {
                shouldOpenIncident = previousStatus != MonitorStatus.Down;
                CurrentStatus = MonitorStatus.Down;
                NextCheckAtUtc = checkedAtUtc.AddSeconds(IntervalSeconds);
            }
            else
            {
                // Fast verification re-check before declaring a confirmed incident
                CurrentStatus = MonitorStatus.Degraded;
                NextCheckAtUtc = checkedAtUtc.AddSeconds(Math.Min(15, IntervalSeconds));
            }
        }

        MarkUpdated();
        return new MonitorTransitionResult(shouldOpenIncident, shouldResolveIncident, previousStatus, CurrentStatus);
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        CurrentStatus = paused ? MonitorStatus.Paused : MonitorStatus.Pending;
        if (!paused)
        {
            ConsecutiveFailures = 0;
            NextCheckAtUtc = DateTime.UtcNow;
        }
        MarkUpdated();
    }

    public void RecordSslInspection(
        bool isValid,
        string? issuer,
        string? subject,
        DateTime? validFromUtc,
        DateTime? expiresAtUtc,
        string? error,
        DateTime checkedAtUtc)
    {
        SslIsValid = isValid;
        SslIssuer = issuer;
        SslSubject = subject;
        SslValidFromUtc = validFromUtc;
        SslExpiresAtUtc = expiresAtUtc;
        SslError = error;
        LastSslCheckedAtUtc = checkedAtUtc;
        MarkUpdated();
    }

    public void SetSlaTarget(double slaTargetPercent)
    {
        SlaTargetPercent = Math.Round(Math.Clamp(slaTargetPercent, 90.0, 100.0), 3);
        MarkUpdated();
    }

    public SslHealthStatus GetSslHealthStatus(DateTime utcNow)
    {
        if (!Url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return SslHealthStatus.NotApplicable;
        }

        if (SslIsValid == false)
        {
            return SslHealthStatus.Invalid;
        }

        if (!SslExpiresAtUtc.HasValue)
        {
            return SslHealthStatus.Pending;
        }

        var remaining = SslExpiresAtUtc.Value - utcNow;
        if (remaining <= TimeSpan.Zero)
        {
            return SslHealthStatus.Expired;
        }

        if (remaining <= TimeSpan.FromDays(7))
        {
            return SslHealthStatus.Critical;
        }

        if (remaining <= TimeSpan.FromDays(30))
        {
            return SslHealthStatus.ExpiringSoon;
        }

        return SslHealthStatus.Healthy;
    }
}
