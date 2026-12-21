using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace PulseWatch.Worker;

public static class DependencyInjection
{
    public static IServiceCollection AddPulseWatchWorker(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<MonitoringOptions>(configuration.GetSection(MonitoringOptions.SectionName));
        services.AddSingleton<MonitorJobChannel>();
        services.AddHostedService<MonitorSchedulerService>();
        services.AddHostedService<MonitorExecutionWorkerService>();
        services.AddHostedService<SslMonitorWorkerService>();
        services.AddHostedService<DailyUptimeRollupWorkerService>();
        return services;
    }
}
