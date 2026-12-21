using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Worker;

public sealed class SslMonitorWorkerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ISslCertificateInspector _sslInspector;
    private readonly MonitoringOptions _options;
    private readonly ILogger<SslMonitorWorkerService> _logger;

    public SslMonitorWorkerService(
        IServiceScopeFactory scopeFactory,
        ISslCertificateInspector sslInspector,
        IOptions<MonitoringOptions> options,
        ILogger<SslMonitorWorkerService> logger)
    {
        _scopeFactory = scopeFactory;
        _sslInspector = sslInspector;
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

        // Run an initial sweep shortly after startup, then poll on interval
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
            var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

            var olderThanUtc = DateTime.UtcNow.AddHours(-Math.Max(1, _options.SslRefreshHours));
            var dueMonitors = await monitorRepo.GetHttpsMonitorsDueForSslCheckAsync(olderThanUtc, batchSize: 25, ct);

            if (dueMonitors.Count == 0)
            {
                return;
            }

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
            }

            await unitOfWork.SaveChangesAsync(ct);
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
