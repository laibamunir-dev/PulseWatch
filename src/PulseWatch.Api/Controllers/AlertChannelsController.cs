using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.AlertChannels;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/alert-channels")]
public sealed class AlertChannelsController : ApiControllerBase
{
    private readonly ISender _sender;

    public AlertChannelsController(ISender sender) => _sender = sender;

    [HttpGet]
    public async Task<IActionResult> GetAll(CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetAlertChannelsQuery(), ct));

    [HttpGet("deliveries")]
    public async Task<IActionResult> GetDeliveries([FromQuery] int take = 50, CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetAlertDeliveryLogsQuery(take), ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateAlertChannelCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));

    public sealed record UpdateAlertChannelRequest(
        string Name,
        string Target,
        string? SigningSecret,
        bool NotifyOnDown,
        bool NotifyOnRecovery,
        bool NotifyOnSslExpiry,
        bool IsEnabled);

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateAlertChannelRequest request, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new UpdateAlertChannelCommand(
            id,
            request.Name,
            request.Target,
            request.SigningSecret,
            request.NotifyOnDown,
            request.NotifyOnRecovery,
            request.NotifyOnSslExpiry,
            request.IsEnabled), ct));

    [HttpPost("{id:guid}/test")]
    public async Task<IActionResult> SendTest(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new SendTestAlertCommand(id), ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct) =>
        ToActionResult(await _sender.Send(new DeleteAlertChannelCommand(id), ct));
}
