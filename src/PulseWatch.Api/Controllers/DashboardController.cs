using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Features.Dashboard;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/dashboard")]
public sealed class DashboardController : ApiControllerBase
{
    private readonly ISender _sender;

    public DashboardController(ISender sender) => _sender = sender;

    [HttpGet("overview")]
    public async Task<IActionResult> GetOverview(CancellationToken ct) =>
        ToActionResult(await _sender.Send(new GetAgencyOverviewQuery(), ct));
}
