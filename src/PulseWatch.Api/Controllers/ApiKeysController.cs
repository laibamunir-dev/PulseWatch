using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.ApiKeys;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/api-keys")]
public sealed class ApiKeysController : ApiControllerBase
{
    private readonly ISender _sender;

    public ApiKeysController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetApiKeysQuery(), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateApiKeyCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new RevokeApiKeyCommand(id), ct));
}
