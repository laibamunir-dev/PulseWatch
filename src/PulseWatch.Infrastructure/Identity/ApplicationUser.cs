using Microsoft.AspNetCore.Identity;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public Guid WorkspaceId { get; set; }
    public string FullName { get; set; } = default!;
    public string Role { get; set; } = "Owner";
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public Workspace Workspace { get; set; } = default!;
}
