namespace PulseWatch.Worker;

public sealed class MonitoringOptions
{
    public const string SectionName = "Monitoring";

    public bool EnableBackgroundWorker { get; set; } = true;
    public int SchedulerPollIntervalSeconds { get; set; } = 5;
    public int BatchSize { get; set; } = 50;
    public int WorkerConcurrency { get; set; } = 8;
    public int LeaseDurationSeconds { get; set; } = 60;
    public int SslPollIntervalMinutes { get; set; } = 15;
    public int SslRefreshHours { get; set; } = 6;
}
