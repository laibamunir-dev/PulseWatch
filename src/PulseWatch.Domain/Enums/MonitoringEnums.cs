namespace PulseWatch.Domain.Enums;

public enum MonitorType
{
    Website = 1,
    Api = 2,
    Keyword = 3
}

public enum MonitorStatus
{
    Pending = 0,
    Up = 1,
    Degraded = 2,
    Down = 3,
    Paused = 4
}

public enum FailureType
{
    None = 0,
    DnsFailure = 1,
    ConnectionTimeout = 2,
    ConnectionRefused = 3,
    SslError = 4,
    Http4xx = 5,
    Http5xx = 6,
    KeywordMismatch = 7,
    SsrfBlocked = 8,
    UnexpectedError = 9
}

public enum IncidentStatus
{
    Open = 1,
    Investigating = 2,
    Resolved = 3
}

public enum WorkspacePlan
{
    Free = 1,
    Freelancer = 2,
    Agency = 3
}
