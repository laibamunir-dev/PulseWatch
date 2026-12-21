using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Worker;

public sealed class SslMonitorWorkerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISslCertificateInspector _sslInspector;
    private readonly IAlertNotificationDispatcher _alertDispatcher;
    private readonly MonitoringOptions _options;
    private readonly ILogger<SslMonitorWorkerService> _logger;

    public SslMonitorWorkerService(
        IServiceScopeFactory scopeFactory,
        ISslCertificateInspector sslInspector,
        IAlertNotificationDispatcher alertDispatcher,
        IOptions<MonitoringOptions> options,
        ILogger<SslMonitorWorkerService> logger)
    {
        _scopeFactory = scopeFactory;
        _sslInspector = sslInspector;
        _alertDispatcher = alertDispatcher;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EnableBackgroundWorker)
        {
            return;
        }

        _logger.LogInformation(
            "PulseWatch SslMonitorWorkerService started (poll={Poll}m, refresh={Refresh}h).",
            _options.SslPollIntervalMinutes,
            _options.SslRefreshHours);

        await SweepDueCertificatesAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(Math.Max(1, _options.SslPollIntervalMinutes)));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await SweepDueCertificatesAsync(stoppingToken);
        }
    }

    private async Task SweepDueCertificatesAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var monitorRepo = scope.ServiceProvider.GetRequiredService<IMonitorRepository>();
            var alertRepo = scope.ServiceProvider.GetRequiredService<IAlertChannelRepository>();
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var now = DateTime.UtcNow;
            var olderThanUtc = now.AddHours(-Math.Max(1, _options.SslRefreshHours));
            var dueMonitors = await monitorRepo.GetHttpsMonitorsDueForSslCheckAsync(olderThanUtc, batchSize: 25, ct);

            if (dueMonitors.Count == 0)
            {
                return;
            }

            var sslAlertsToSend = new List<AlertDispatchPayload>();

            foreach (var monitor in dueMonitors)
            {
                var result = await _sslInspector.InspectAsync(monitor.Url, ct);
                monitor.RecordSslInspection(
                    result.IsValid,
                    result.Issuer,
                    result.Subject,
                    result.ValidFromUtc,
                    result.ExpiresAtUtc,
                    result.Error,
                    result.CheckedAtUtc);

                var health = monitor.GetSslHealthStatus(now);
                if (health is SslHealthStatus.Critical or SslHealthStatus.Expired or SslHealthStatus.Invalid)
                {
                    var recentlyAlerted = await alertRepo.HasRecentSslAlertAsync(monitor.Id, now.AddHours(-24), ct);
                    if (!recentlyAlerted)
                    {
                        var daysText = monitor.SslExpiresAtUtc.HasValue
                            ? $"{Math.Max(0, (int)(monitor.SslExpiresAtUtc.Value - now).TotalDays)} day(s) remaining"
                            : "certificate error";

                        sslAlertsToSend.Add(new AlertDispatchPayload(
                            monitor.WorkspaceId,
                            monitor.ClientId,
                            monitor.Id,
                            IncidentId: null,
                            AlertEventType.SslExpiring,
                            Title: $"SSL Alert ({health}): {monitor.Name}",
                            MonitorName: monitor.Name,
                            MonitorUrl: monitor.Url,
                            Summary: monitor.SslError ?? $"SSL certificate status is {health} ({daysText}).",
                            SuggestedAction: "Renew the TLS certificate or verify Certbot / Cloudflare / hosting SSL auto-renewal.",
                            OccurredAtUtc: now));
                    }
                }
            }

            await unitOfWork.SaveChangesAsync(ct);

            foreach (var alert in sslAlertsToSend)
            {
                await _alertDispatcher.DispatchMatchingAlertsAsync(alert, ct);
            }

            _logger.LogInformation("Completed SSL certificate inspection for {Count} HTTPS monitors.", dueMonitors.Count);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Graceful shutdown
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during scheduled SSL certificate inspection sweep.");
        }
    }
}
