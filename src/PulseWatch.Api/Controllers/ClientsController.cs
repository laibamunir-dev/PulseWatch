using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Clients;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/clients")]
public sealed class ClientsController : ApiControllerBase
{
    private readonly ISender _sender;

    public ClientsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetClientsQuery(includeInactive), ct));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetClientByIdQuery(id), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateClientCommand command, CancellationToken ct)
    {
        var result = await _sender.Send(command, ct);
        return result.IsSuccess
            ? ToCreatedResult(result, nameof(GetById), new { id = result.Value.Id })
            : ToActionResult(result);
    }

    public sealed record UpdateClientRequest(string Name, string ContactEmail, string? CompanyUrl, string? Notes);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateClientRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(
            new UpdateClientCommand(id, request.Name, request.ContactEmail, request.CompanyUrl, request.Notes), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new DeleteClientCommand(id), ct));
}
