using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Worker;

public sealed class DailyUptimeRollupWorkerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MonitoringOptions _options;
    private readonly ILogger<DailyUptimeRollupWorkerService> _logger;

    public DailyUptimeRollupWorkerService(
        IServiceScopeFactory scopeFactory,
        IOptions<MonitoringOptions> options,
        ILogger<DailyUptimeRollupWorkerService> logger)
    {
        _scopeFactory = scopeFactory;
        _options = options.Value;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EnableBackgroundWorker)
        {
            return;
        }

        _logger.LogInformation("PulseWatch DailyUptimeRollupWorkerService started (interval=60m).");

        await RunRollupAsync(stoppingToken);

        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            await RunRollupAsync(stoppingToken);
        }
    }

    private async Task RunRollupAsync(CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var analyticsRepo = scope.ServiceProvider.GetRequiredService<IAnalyticsRepository>();

            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            await analyticsRepo.UpsertDailyRollupsForDateAsync(today.AddDays(-1), ct);
            await analyticsRepo.UpsertDailyRollupsForDateAsync(today, ct);

            _logger.LogDebug("Completed daily uptime rollup for {Yesterday} and {Today}.", today.AddDays(-1), today);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Graceful shutdown
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during daily uptime rollup aggregation.");
        }
    }
}
