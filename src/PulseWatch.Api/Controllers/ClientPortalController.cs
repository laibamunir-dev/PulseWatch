using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.ClientPortal;

namespace PulseWatch.Api.Controllers;

public sealed class ClientPortalController : ApiControllerBase
{
    private readonly ISender _sender;

    public ClientPortalController(ISender sender) => _sender = sender;

    public sealed record EnablePortalRequest(string? PreferredSlug = null);

    [Authorize]
    [HttpPost("/api/v1/clients/{clientId:guid}/portal/enable")]
    public async Task<IActionResult> Enable(Guid clientId, [FromBody] EnablePortalRequest? request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new EnableClientPortalCommand(clientId, request?.PreferredSlug), ct));

    [Authorize]
    [HttpPost("/api/v1/clients/{clientId:guid}/portal/regenerate-token")]
    public async Task<IActionResult> RegenerateToken(Guid clientId, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new RegenerateClientPortalTokenCommand(clientId), ct));

    [Authorize]
    [HttpPost("/api/v1/clients/{clientId:guid}/portal/disable")]
    public async Task<IActionResult> Disable(Guid clientId, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new DisableClientPortalCommand(clientId), ct));

    [AllowAnonymous]
    [HttpGet("/api/v1/portal/{portalSlug}")]
    public async Task<IActionResult> GetPortalOverview(
        string portalSlug,
        [FromQuery] string? token = null,
        [FromQuery] int days = 30,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetClientPortalOverviewQuery(portalSlug, token, days), ct));

    [AllowAnonymous]
    [HttpGet("/api/v1/portal/{portalSlug}/report.pdf")]
    public async Task<IActionResult> DownloadPortalPdfReport(
        string portalSlug,
        [FromQuery] string? token = null,
        [FromQuery] int days = 30,
        CancellationToken ct = default)
    {
        var result = await _sender.Send(new GeneratePortalClientPdfReportQuery(portalSlug, token, days), ct);
        if (result.IsFailure)
        {
            return ToActionResult(result);
        }

        return File(result.Value.Content, "application/pdf", result.Value.FileName);
    }
}
