using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace PulseWatch.Api.Hubs;

[Authorize]
public sealed class MonitoringHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        var workspaceId = Context.User?.FindFirst("workspace_id")?.Value;
        if (!string.IsNullOrWhiteSpace(workspaceId))
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GetWorkspaceGroup(workspaceId));
        }

        await base.OnConnectedAsync();
    }

    public static string GetWorkspaceGroup(Guid workspaceId) => $"workspace:{workspaceId}";
    public static string GetWorkspaceGroup(string workspaceId) => $"workspace:{workspaceId}";
}
