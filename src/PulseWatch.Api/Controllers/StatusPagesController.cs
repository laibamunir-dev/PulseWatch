using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.StatusPages;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/status-pages")]
public sealed class StatusPagesController : ApiControllerBase
{
    private readonly ISender _sender;

    public StatusPagesController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetStatusPagesQuery(), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateStatusPageCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));

    public sealed record UpdateStatusPageRequest(
        string Title,
        string? Description,
        string? LogoUrl,
        string? BrandColorHex,
        string? CustomDomain,
        bool IsPublic,
        bool IsEnabled);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateStatusPageRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new UpdateStatusPageCommand(
            id,
            request.Title,
            request.Description,
            request.LogoUrl,
            request.BrandColorHex,
            request.CustomDomain,
            request.IsPublic,
            request.IsEnabled), ct));

    public sealed record SetStatusPageMonitorsRequest(List<Guid> MonitorIds);

    [HttpPut("{id:guid}/monitors")]
    public async Task<IActionResult> SetMonitors(Guid id, [FromBody] SetStatusPageMonitorsRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new SetStatusPageMonitorsCommand(id, request.MonitorIds), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new DeleteStatusPageCommand(id), ct));

    [AllowAnonymous]
    [HttpGet("/api/v1/public/status/{slug}")]
    public async Task<IActionResult> GetPublic(string slug, [FromQuery] string? token = null, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetPublicStatusPageQuery(slug, token), ct));
}
