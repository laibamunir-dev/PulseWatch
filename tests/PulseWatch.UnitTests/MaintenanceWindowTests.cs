using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class MaintenanceWindowTests
{
    [Fact]
    public void MaintenanceWindow_ShouldMatchScopeAndActiveTimeBounds_AndRespectCancellation()
    {
        var workspaceId = Guid.NewGuid();
        var clientId = Guid.NewGuid();
        var otherClientId = Guid.NewGuid();
        var monitorId = Guid.NewGuid();
        var start = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
        var end = start.AddHours(2);

        var clientWindow = new MaintenanceWindow(
            workspaceId, clientId, monitorId: null, "DB Upgrade", "PostgreSQL 16 upgrade", start, end, Guid.NewGuid());

        clientWindow.Scope.Should().Be(MaintenanceScope.Client);
        clientWindow.IsActiveAt(start.AddMinutes(-1)).Should().BeFalse();
        clientWindow.IsActiveAt(start.AddMinutes(30)).Should().BeTrue();
        clientWindow.IsActiveAt(end.AddSeconds(1)).Should().BeFalse();

        clientWindow.AppliesTo(workspaceId, clientId, monitorId).Should().BeTrue();
        clientWindow.AppliesTo(workspaceId, otherClientId, monitorId).Should().BeFalse();

        clientWindow.Cancel();
        clientWindow.IsActiveAt(start.AddMinutes(30)).Should().BeFalse();
    }

    [Fact]
    public void MaintenanceWindow_ShouldThrow_WhenEndIsNotAfterStart()
    {
        var now = DateTime.UtcNow;
        var act = () => new MaintenanceWindow(Guid.NewGuid(), null, null, "Invalid", null, now, now, Guid.NewGuid());
        act.Should().Throw<ArgumentException>();
    }
}
