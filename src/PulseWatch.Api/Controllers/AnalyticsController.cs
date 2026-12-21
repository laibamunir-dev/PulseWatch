using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Analytics;
using PulseWatch.Application.Features.ClientPortal;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/analytics")]
public sealed class AnalyticsController : ApiControllerBase
{
    private readonly ISender _sender;

    public AnalyticsController(ISender sender) => _sender = sender;

    [HttpGet("monitors/{monitorId:guid}")]
    public async Task<IActionResult> GetMonitorUptime(
        Guid monitorId,
        [FromQuery] int days = 30,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetMonitorUptimeAnalyticsQuery(monitorId, days), ct));

    [HttpGet("clients/{clientId:guid}")]
    public async Task<IActionResult> GetClientReport(
        Guid clientId,
        [FromQuery] int days = 30,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetClientUptimeReportQuery(clientId, days), ct));

    [HttpGet("clients/{clientId:guid}/report.pdf")]
    public async Task<IActionResult> DownloadClientPdfReport(
        Guid clientId,
        [FromQuery] int days = 30,
        CancellationToken ct = default)
    {
        var result = await _sender.Send(new GenerateClientPdfReportQuery(clientId, days), ct);
        if (result.IsFailure)
        {
            return ToActionResult(result);
        }

        return File(result.Value.Content, "application/pdf", result.Value.FileName);
    }
}
