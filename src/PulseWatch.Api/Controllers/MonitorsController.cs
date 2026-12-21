using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Monitors;
using PulseWatch.Application.Features.Ssl;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/monitors")]
public sealed class MonitorsController : ApiControllerBase
{
    private readonly ISender _sender;

    public MonitorsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? clientId = null,
        [FromQuery] MonitorStatus? status = null,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetMonitorsQuery(clientId, status), ct));

    [HttpGet("ssl-status")]
    public async Task<IActionResult> GetSslStatus([FromQuery] Guid? clientId = null, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetSslStatusOverviewQuery(clientId), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, [FromQuery] int recentChecks = 30, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetMonitorByIdQuery(id, recentChecks), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMonitorCommand command, CancellationToken ct)
    {
        var result = await _sender.Send(command, ct);
        return result.IsSuccess
            ? ToCreatedResult(result, nameof(GetById), new { id = result.Value.Id })
            : ToActionResult(result);
    }

    [HttpPost("{id:guid}/inspect-ssl")]
    public async Task<IActionResult> InspectSslNow(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new InspectMonitorSslNowCommand(id), ct));

    public sealed record TogglePauseRequest(bool IsPaused);

    [HttpPatch("{id:guid}/pause")]
    public async Task<IActionResult> TogglePause(Guid id, [FromBody] TogglePauseRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new TogglePauseMonitorCommand(id, request.IsPaused), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new DeleteMonitorCommand(id), ct));
}
