using Microsoft.Extensions.Diagnostics.HealthChecks;
using PulseWatch.Infrastructure.Persistence;

namespace PulseWatch.Api.Health;

public sealed class DatabaseHealthCheck : IHealthCheck
{
    private readonly PulseWatchDbContext _dbContext;

    public DatabaseHealthCheck(PulseWatchDbContext dbContext) => _dbContext = dbContext;

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var canConnect = await _dbContext.Database.CanConnectAsync(cancellationToken);
            return canConnect
                ? HealthCheckResult.Healthy("PostgreSQL connection succeeded.")
                : HealthCheckResult.Unhealthy("PostgreSQL connection failed.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("PostgreSQL connectivity error.", ex);
        }
    }
}
