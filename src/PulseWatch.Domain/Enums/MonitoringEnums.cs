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

public enum IncidentEventType
{
    Opened = 1,
    StatusChanged = 2,
    Assigned = 3,
    NoteAdded = 4,
    AutoResolved = 5,
    ManuallyResolved = 6,
    DeploymentCorrelated = 7
}

public enum SslHealthStatus
{
    NotApplicable = 0,
    Healthy = 1,
    ExpiringSoon = 2,
    Critical = 3,
    Expired = 4,
    Invalid = 5,
    Pending = 6
}

public enum MaintenanceScope
{
    Workspace = 1,
    Client = 2,
    Monitor = 3
}

public enum WorkspacePlan
{
    Free = 1,
    Freelancer = 2,
    Agency = 3
}

public enum SubscriptionStatus
{
    Active = 1,
    Trialing = 2,
    PastDue = 3,
    Cancelled = 4
}

public enum AlertChannelType
{
    Email = 1,
    Discord = 2,
    Slack = 3,
    Webhook = 4
}

public enum AlertEventType
{
    MonitorDown = 1,
    MonitorRecovered = 2,
    SslExpiring = 3,
    TestAlert = 4
}

public enum StatusPageOverallState
{
    Operational = 1,
    Degraded = 2,
    MajorOutage = 3
}

public enum MaintenanceCategory
{
    BugFix = 1,
    SecurityPatch = 2,
    DependencyUpdate = 3,
    PerformanceTuning = 4,
    Infrastructure = 5,
    SslRenewal = 6,
    Other = 7
}

public enum MaintenanceLogStatus
{
    Planned = 1,
    InProgress = 2,
    Completed = 3
}

public enum DeploymentSource
{
    GitHubWebhook = 1,
    ManualApi = 2
}

public enum RecommendationSeverity
{
    Info = 1,
    Warning = 2,
    Critical = 3
}
