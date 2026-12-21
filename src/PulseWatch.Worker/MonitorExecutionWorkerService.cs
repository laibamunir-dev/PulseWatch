using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common.Diagnostics;
using PulseWatch.Application.Common.Observability;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Worker;

public sealed class MonitorExecutionWorkerService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly MonitorJobChannel _jobChannel;
    private readonly IMonitorHttpChecker _httpChecker;
    private readonly IMonitorRealtimeNotifier _realtimeNotifier;
    private readonly IAlertNotificationDispatcher _alertDispatcher;
    private readonly MonitoringOptions _options;
    private readonly ILogger<MonitorExecutionWorkerService> _logger;

    public MonitorExecutionWorkerService(
        IServiceScopeFactory scopeFactory,
        MonitorJobChannel jobChannel,
        IMonitorHttpChecker httpChecker,
        IMonitorRealtimeNotifier realtimeNotifier,
        IAlertNotificationDispatcher alertDispatcher,
        IOptions<MonitoringOptions> options,
        ILogger<MonitorExecutionWorkerService> logger)
    {
        _scopeFactory = scopeFactory;
        _jobChannel = jobChannel;
        _httpChecker = httpChecker;
        _realtimeNotifier = realtimeNotifier;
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

        var workerCount = Math.Clamp(_options.WorkerConcurrency, 1, 32);
        _logger.LogInformation("Starting {WorkerCount} concurrent monitor execution workers.", workerCount);

        var workers = Enumerable.Range(0, workerCount)
            .Select(workerId => RunConsumerLoopAsync(workerId, stoppingToken))
            .ToArray();

        await Task.WhenAll(workers);
    }

    private async Task RunConsumerLoopAsync(int workerId, CancellationToken stoppingToken)
    {
        await foreach (var monitorId in _jobChannel.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ProcessMonitorAsync(monitorId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Worker #{WorkerId} failed processing monitor {MonitorId}.", workerId, monitorId);
            }
        }
    }

    private async Task ProcessMonitorAsync(Guid monitorId, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var monitorRepo = scope.ServiceProvider.GetRequiredService<IMonitorRepository>();
        var incidentRepo = scope.ServiceProvider.GetRequiredService<IIncidentRepository>();
        var maintenanceRepo = scope.ServiceProvider.GetRequiredService<IMaintenanceWindowRepository>();
        var deploymentRepo = scope.ServiceProvider.GetRequiredService<IDeploymentRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var monitor = await monitorRepo.GetByIdForWorkerAsync(monitorId, ct);
        if (monitor is null || monitor.IsPaused)
        {
            return;
        }

        using var activity = PulseWatchTelemetry.ActivitySource.StartActivity("ExecuteMonitorCheck");
        activity?.SetTag("monitor.id", monitor.Id.ToString());
        activity?.SetTag("monitor.url", monitor.Url);

        var checkResult = await _httpChecker.ExecuteCheckAsync(monitor, ct);

        PulseWatchTelemetry.ChecksExecuted.Add(1,
            new KeyValuePair<string, object?>("success", checkResult.IsSuccess),
            new KeyValuePair<string, object?>("failure_type", checkResult.FailureType.ToString()));
        PulseWatchTelemetry.CheckDurationMs.Record(checkResult.ResponseTimeMs,
            new KeyValuePair<string, object?>("monitor_type", monitor.MonitorType.ToString()));

        var checkEntity = new MonitorCheck(
            monitor.Id,
            checkResult.IsSuccess,
            checkResult.StatusCode,
            checkResult.ResponseTimeMs,
            checkResult.FailureType,
            checkResult.DiagnosticMessage,
            checkResult.SslExpiresAtUtc,
            checkResult.CheckedAtUtc);

        await monitorRepo.AddCheckAsync(checkEntity, ct);

        var transition = monitor.RecordCheckResult(
            checkResult.IsSuccess,
            checkResult.CheckedAtUtc,
            checkResult.SslExpiresAtUtc);

        Incident? changedIncident = null;
        AlertEventType? alertEvent = null;

        if (transition.ShouldOpenIncident)
        {
            var inMaintenance = await maintenanceRepo.HasActiveWindowAsync(
                monitor.WorkspaceId,
                monitor.ClientId,
                monitor.Id,
                checkResult.CheckedAtUtc,
                ct);

            if (inMaintenance)
            {
                _logger.LogInformation(
                    "Suppressed incident for monitor {MonitorName} ({MonitorId}) because a planned maintenance window is active.",
                    monitor.Name, monitor.Id);
            }
            else
            {
                var previousSuccess = await monitorRepo.GetLastSuccessfulCheckTimeAsync(monitor.Id, ct);
                var recommendation = FailureDiagnosticAdvisor.Build(
                    checkResult.FailureType,
                    checkResult.StatusCode,
                    checkResult.ResponseTimeMs,
                    checkResult.DiagnosticMessage);

                changedIncident = new Incident(
                    monitor.WorkspaceId,
                    monitor.Id,
                    checkResult.FailureType,
                    recommendation.Summary,
                    recommendation.SuggestedAction,
                    checkResult.CheckedAtUtc,
                    checkResult.StatusCode,
                    checkResult.ResponseTimeMs,
                    previousSuccess);

                var recentDeployment = await deploymentRepo.GetMostRecentDeploymentBeforeAsync(
                    monitor.Id,
                    checkResult.CheckedAtUtc,
                    checkResult.CheckedAtUtc.AddMinutes(-DeploymentCorrelator.DefaultCorrelationWindowMinutes),
                    ct);

                var correlation = DeploymentCorrelator.Evaluate(recentDeployment, checkResult.CheckedAtUtc);
                if (correlation is not null)
                {
                    changedIncident.AttachCorrelatedDeployment(
                        correlation.DeploymentId,
                        correlation.Summary,
                        checkResult.CheckedAtUtc);
                }

                await incidentRepo.AddAsync(changedIncident, ct);
                alertEvent = AlertEventType.MonitorDown;
                PulseWatchTelemetry.IncidentsOpened.Add(1,
                    new KeyValuePair<string, object?>("failure_type", checkResult.FailureType.ToString()));
                _logger.LogWarning(
                    "Incident opened for monitor {MonitorName} ({MonitorId}): {Summary}",
                    monitor.Name, monitor.Id, recommendation.Summary);
            }
        }
        else if (transition.ShouldResolveIncident)
        {
            var openIncident = await incidentRepo.GetOpenForMonitorAsync(monitor.Id, ct);
            if (openIncident is not null)
            {
                var resolveEvent = openIncident.AutoResolve(checkResult.CheckedAtUtc, checkResult.ResponseTimeMs);
                await incidentRepo.AddTimelineEventAsync(resolveEvent, ct);
                changedIncident = openIncident;
                alertEvent = AlertEventType.MonitorRecovered;
                PulseWatchTelemetry.IncidentsResolved.Add(1);
                _logger.LogInformation(
                    "Incident {IncidentId} resolved for monitor {MonitorName}.",
                    openIncident.Id, monitor.Name);
            }
        }

        await unitOfWork.SaveChangesAsync(ct);

        await _realtimeNotifier.NotifyMonitorCheckedAsync(new MonitorStatusBroadcast(
            monitor.WorkspaceId,
            monitor.ClientId,
            monitor.Id,
            monitor.Name,
            monitor.CurrentStatus,
            checkResult.StatusCode,
            checkResult.ResponseTimeMs,
            checkResult.FailureType,
            checkResult.DiagnosticMessage,
            checkResult.CheckedAtUtc), ct);

        if (changedIncident is not null)
        {
            await _realtimeNotifier.NotifyIncidentChangedAsync(new IncidentBroadcast(
                monitor.WorkspaceId,
                monitor.Id,
                changedIncident.Id,
                monitor.Name,
                changedIncident.Status,
                changedIncident.FailureType,
                changedIncident.DiagnosticSummary,
                changedIncident.SuggestedAction,
                checkResult.CheckedAtUtc), ct);

            if (alertEvent.HasValue)
            {
                var title = alertEvent.Value == AlertEventType.MonitorDown
                    ? $"Monitor Down: {monitor.Name}"
                    : $"Monitor Recovered: {monitor.Name}";

                var summary = alertEvent.Value == AlertEventType.MonitorDown
                    ? string.IsNullOrWhiteSpace(changedIncident.DeploymentCorrelationSummary)
                        ? changedIncident.DiagnosticSummary
                        : $"{changedIncident.DiagnosticSummary}\n{changedIncident.DeploymentCorrelationSummary}"
                    : $"Service recovered after {changedIncident.GetDurationSeconds(checkResult.CheckedAtUtc)}s (latest response: {checkResult.ResponseTimeMs} ms).";

                var suggestedAction = alertEvent.Value == AlertEventType.MonitorDown
                    ? changedIncident.SuggestedAction
                    : "Review the incident timeline and record a root-cause note if needed.";

                await _alertDispatcher.DispatchMatchingAlertsAsync(new AlertDispatchPayload(
                    monitor.WorkspaceId,
                    monitor.ClientId,
                    monitor.Id,
                    changedIncident.Id,
                    alertEvent.Value,
                    title,
                    monitor.Name,
                    monitor.Url,
                    summary,
                    suggestedAction,
                    checkResult.CheckedAtUtc), ct);
            }
        }
    }
}
