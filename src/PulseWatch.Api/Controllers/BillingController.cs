using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Billing;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Api.Controllers;

[Route("api/v1/billing")]
public sealed class BillingController : ApiControllerBase
{
    private readonly ISender _sender;

    public BillingController(ISender sender) => _sender = sender;

    [AllowAnonymous]
    [HttpGet("plans")]
    public IActionResult GetPlans() => Ok(PlanCatalog.GetAll());

    [Authorize]
    [HttpGet("usage")]
    public async Task<IActionResult> GetUsage(CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetWorkspaceBillingUsageQuery(), ct));

    [Authorize]
    [HttpPost("plan")]
    public async Task<IActionResult> ChangePlan([FromBody] ChangeWorkspacePlanCommand command, CancellationToken ct) =>
        ToActionResult(await _sender.Send(command, ct));
}
