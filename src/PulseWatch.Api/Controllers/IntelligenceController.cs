using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Intelligence;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/intelligence")]
public sealed class IntelligenceController : ApiControllerBase
{
    private readonly ISender _sender;

    public IntelligenceController(ISender sender) => _sender = sender;

    [HttpGet("sla")]
    public async Task<IActionResult> GetSlaCompliance([FromQuery] int days = 30, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetSlaComplianceQuery(days), ct));

    [HttpGet("recommendations")]
    public async Task<IActionResult> GetRecommendations([FromQuery] int days = 30, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetMaintenanceRecommendationsQuery(days), ct));

    public sealed record UpdateSlaTargetRequest(double SlaTargetPercent);

    [HttpPatch("/api/v1/monitors/{monitorId:guid}/sla")]
    public async Task<IActionResult> UpdateMonitorSla(
        Guid monitorId,
        [FromBody] UpdateSlaTargetRequest request,
        CancellationToken ct) =>
        ToActionResult(await _sender.Send(new UpdateMonitorSlaTargetCommand(monitorId, request.SlaTargetPercent), ct));
}
