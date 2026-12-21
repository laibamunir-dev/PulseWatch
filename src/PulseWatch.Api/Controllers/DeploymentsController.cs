using System.Text;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Deployments;

namespace PulseWatch.Api.Controllers;

public sealed class DeploymentsController : ApiControllerBase
{
    private readonly ISender _sender;

    public DeploymentsController(ISender sender) => _sender = sender;

    [Authorize]
    [HttpGet("/api/v1/deployments")]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? monitorId = null,
        [FromQuery] int take = 50,
        CancellationToken ct = default) =>
        ToActionResult(await _sender.Send(new GetDeploymentsQuery(monitorId, take), ct));

    [Authorize]
    [HttpPost("/api/v1/deployments")]
    public async Task<IActionResult> RecordManual([FromBody] RecordManualDeploymentCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));

    public sealed record ConfigureGitHubWebhookRequest(
        string RepositoryFullName,
        string? BranchFilter = null,
        string? EnvironmentFilter = null,
        bool IsEnabled = true);

    [Authorize]
    [HttpPut("/api/v1/monitors/{monitorId:guid}/github-webhook")]
    public async Task<IActionResult> ConfigureGitHubWebhook(
        Guid monitorId,
        [FromBody] ConfigureGitHubWebhookRequest request,
        CancellationToken ct) =>
        ToActionResult(await _sender.Send(new ConfigureGitHubWebhookCommand(
            monitorId,
            request.RepositoryFullName,
            request.BranchFilter,
            request.EnvironmentFilter,
            request.IsEnabled), ct));

    [AllowAnonymous]
    [HttpPost("/api/v1/webhooks/github/{monitorId:guid}")]
    public async Task<IActionResult> ReceiveGitHubWebhook(Guid monitorId, CancellationToken ct)
    {
        using var reader = new StreamReader(Request.Body, Encoding.UTF8);
        var rawPayload = await reader.ReadToEndAsync(ct);

        var eventName = Request.Headers["X-GitHub-Event"].ToString();
        var signatureHeader = Request.Headers["X-Hub-Signature-256"].ToString();

        var result = await _sender.Send(
            new ProcessGitHubWebhookCommand(monitorId, eventName, signatureHeader, rawPayload), ct);

        return ToActionResult(result);
    }
}
