using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.MaintenanceWindows;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/maintenance-windows")]
public sealed class MaintenanceWindowsController : ApiControllerBase
{
    private readonly ISender _sender;

    public MaintenanceWindowsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool activeOnly = false, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetMaintenanceWindowsQuery(activeOnly), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMaintenanceWindowCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new CancelMaintenanceWindowCommand(id), ct));
}
