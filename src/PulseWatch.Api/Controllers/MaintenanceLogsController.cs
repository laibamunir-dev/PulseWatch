using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.MaintenanceLogs;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/maintenance-logs")]
public sealed class MaintenanceLogsController : ApiControllerBase
{
    private readonly ISender _sender;

    public MaintenanceLogsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? clientId = null,
        [FromQuery] Guid? monitorId = null,
        [FromQuery] MaintenanceLogStatus? status = null,
        [FromQuery] MaintenanceCategory? category = null,
        [FromQuery] int take = 50,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetMaintenanceLogsQuery(clientId, monitorId, status, category, take), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMaintenanceLogCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));

    public sealed record UpdateMaintenanceLogRequest(
        string Title,
        MaintenanceCategory Category,
        MaintenanceLogStatus Status,
        string Description,
        string? WorkPerformed,
        Guid? AssignedToUserId,
        int? TimeSpentMinutes,
        bool VisibleToClient);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateMaintenanceLogRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new UpdateMaintenanceLogCommand(
            id,
            request.Title,
            request.Category,
            request.Status,
            request.Description,
            request.WorkPerformed,
            request.AssignedToUserId,
            request.TimeSpentMinutes,
            request.VisibleToClient), ct));

    public sealed record CompleteMaintenanceLogRequest(string WorkPerformed, int? TimeSpentMinutes = null);

    [HttpPatch("{id:guid}/complete")]
    public async Task<IActionResult> Complete(Guid id, [FromBody] CompleteMaintenanceLogRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(
            new CompleteMaintenanceLogCommand(id, request.WorkPerformed, request.TimeSpentMinutes), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new DeleteMaintenanceLogCommand(id), ct));
}
