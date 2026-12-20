using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Worker;

public sealed class MonitorSchedulerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MonitorJobChannel _jobChannel;
    private readonly MonitoringOptions _options;
    private readonly ILogger<MonitorSchedulerService> _logger;

    public MonitorSchedulerService(
        IServiceScopeFactory scopeFactory,
        MonitorJobChannel jobChannel,
        IOptions<MonitoringOptions> options,
        ILogger<MonitorSchedulerService> logger)
    {
        _scopeFactory = scopeFactory;
        _jobChannel = jobChannel;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EnableBackgroundWorker)
        {
            _logger.LogInformation("PulseWatch MonitorSchedulerService is disabled via configuration.");
            return;
        }

        _logger.LogInformation(
            "PulseWatch MonitorSchedulerService started (poll={Poll}s, batch={Batch}, lease={Lease}s).",
            _options.SchedulerPollIntervalSeconds,
            _options.BatchSize,
            _options.LeaseDurationSeconds);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Max(2, _options.SchedulerPollIntervalSeconds)));

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var monitors = scope.ServiceProvider.GetRequiredService<IMonitorRepository>();

                var claimedIds = await monitors.ClaimDueMonitorIdsAsync(
                    _options.BatchSize,
                    TimeSpan.FromSeconds(_options.LeaseDurationSeconds),
                    stoppingToken);

                foreach (var monitorId in claimedIds)
                {
                    await _jobChannel.EnqueueAsync(monitorId, stoppingToken);
                }

                if (claimedIds.Count > 0)
                {
                    _logger.LogDebug("Claimed and enqueued {Count} due monitors.", claimedIds.Count);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error while polling for due monitors.");
            }
        }
    }
}
