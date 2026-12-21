using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Api.Controllers;

[Authorize]
[Route("api/v1/workspace")]
public sealed class WorkspaceController : ApiControllerBase
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceMemberLookup _memberLookup;

    public WorkspaceController(ICurrentUserService currentUser, IWorkspaceMemberLookup memberLookup)
    {
        _currentUser = currentUser;
        _memberLookup = memberLookup;
    }

    [HttpGet("members")]
    public async Task<IActionResult> GetMembers(CancellationToken ct)
    {
        var members = await _memberLookup.GetMembersAsync(_currentUser.WorkspaceId, ct);
        return Ok(members);
    }
}
