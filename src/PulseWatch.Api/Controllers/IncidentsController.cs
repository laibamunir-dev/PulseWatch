using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Incidents;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/incidents")]
public sealed class IncidentsController : ApiControllerBase
{
    private readonly ISender _sender;

    public IncidentsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] IncidentStatus? status = null,
        [FromQuery] Guid? monitorId = null,
        [FromQuery] Guid? clientId = null,
        [FromQuery] int take = 50,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetIncidentsQuery(status, monitorId, clientId, take), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetIncidentByIdQuery(id), ct));

    public sealed record AssignIncidentRequest(Guid? AssigneeUserId);

    [HttpPatch("{id:guid}/assign")]
    public async Task<IActionResult> Assign(Guid id, [FromBody] AssignIncidentRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new AssignIncidentCommand(id, request.AssigneeUserId), ct));

    public sealed record UpdateIncidentStatusRequest(IncidentStatus Status, string? Note = null);

    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdateIncidentStatusRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new UpdateIncidentStatusCommand(id, request.Status, request.Note), ct));

    public sealed record AddIncidentNoteRequest(string Note);

    [HttpPost("{id:guid}/notes")]
    public async Task<IActionResult> AddNote(Guid id, [FromBody] AddIncidentNoteRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new AddIncidentNoteCommand(id, request.Note), ct));
}
