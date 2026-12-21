using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PulseWatch.Application.Abstractions;
using PulseWatch.Infrastructure.Alerting;
using PulseWatch.Infrastructure.Identity;
using PulseWatch.Infrastructure.Monitoring;
using PulseWatch.Infrastructure.Persistence;
using PulseWatch.Infrastructure.Reporting;

namespace PulseWatch.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddDbContext<PulseWatchDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
            {
                npgsql.EnableRetryOnFailure(maxRetryCount: 3);
            }));

        services.AddIdentityCore<ApplicationUser>(options =>
        {
            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequireNonAlphanumeric = false;
            options.Password.RequiredLength = 8;
            options.User.RequireUniqueEmail = true;
        })
        .AddRoles<IdentityRole<Guid>>()
        .AddEntityFrameworkStores<PulseWatchDbContext>();

        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));

        var redisConnection = configuration.GetConnectionString("Redis");
        if (!string.IsNullOrWhiteSpace(redisConnection))
        {
            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnection;
                options.InstanceName = "PulseWatch:";
            });
        }
        else
        {
            services.AddDistributedMemoryCache();
        }

        services.AddScoped<IIdentityService, IdentityService>();
        services.AddScoped<IWorkspaceMemberLookup, WorkspaceMemberLookup>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IClientRepository, ClientRepository>();
        services.AddScoped<IMonitorRepository, MonitorRepository>();
        services.AddScoped<IIncidentRepository, IncidentRepository>();
        services.AddScoped<IMaintenanceWindowRepository, MaintenanceWindowRepository>();
        services.AddScoped<IAlertChannelRepository, AlertChannelRepository>();
        services.AddScoped<IStatusPageRepository, StatusPageRepository>();
        services.AddScoped<IAnalyticsRepository, AnalyticsRepository>();
        services.AddScoped<IMaintenanceLogRepository, MaintenanceLogRepository>();
        services.AddScoped<IDeploymentRepository, DeploymentRepository>();
        services.AddScoped<IApiKeyRepository, ApiKeyRepository>();
        services.AddScoped<IWorkspaceRepository, WorkspaceRepository>();

        services.AddSingleton<ISsrfUrlValidator, SsrfUrlValidator>();
        services.AddSingleton<IMonitorHttpChecker, SsrfSafeHttpMonitorClient>();
        services.AddSingleton<ISslCertificateInspector, SsrfSafeSslCertificateInspector>();
        services.AddSingleton<IAlertNotificationDispatcher, AlertNotificationDispatcher>();
        services.AddSingleton<IClientPdfReportGenerator, QuestPdfClientReportGenerator>();

        return services;
    }
}
