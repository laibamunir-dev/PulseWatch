using Microsoft.AspNetCore.SignalR;
using PulseWatch.Api.Hubs;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Api.Services;

public sealed class SignalRMonitorRealtimeNotifier : IMonitorRealtimeNotifier
{
    private readonly IHubContext<MonitoringHub> _hubContext;

    public SignalRMonitorRealtimeNotifier(IHubContext<MonitoringHub> hubContext)
    {
        _hubContext = hubContext;
    }

    public Task NotifyMonitorCheckedAsync(MonitorStatusBroadcast payload, CancellationToken ct) =>
        _hubContext.Clients
            .Group(MonitoringHub.GetWorkspaceGroup(payload.WorkspaceId))
            .SendAsync("MonitorChecked", payload, ct);

    public Task NotifyIncidentChangedAsync(IncidentBroadcast payload, CancellationToken ct) =>
        _hubContext.Clients
            .Group(MonitoringHub.GetWorkspaceGroup(payload.WorkspaceId))
            .SendAsync("IncidentChanged", payload, ct);
}
