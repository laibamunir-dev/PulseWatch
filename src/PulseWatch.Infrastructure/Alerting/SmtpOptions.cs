namespace PulseWatch.Infrastructure.Alerting;

public sealed class SmtpOptions
{
    public const string SectionName = "Smtp";

    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public string? Username { get; set; }
    public string? Password { get; set; }
    public string FromEmail { get; set; } = "alerts@pulsewatch.dev";
    public string FromName { get; set; } = "PulseWatch Alerts";
    public bool EnableSsl { get; set; } = true;
}
