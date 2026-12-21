using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class MaintenanceLogTests
{
    [Fact]
    public void Complete_ShouldMarkCompletedWithTimestampAndWorkSummary()
    {
        var performedAt = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);
        var completedAt = performedAt.AddMinutes(45);

        var log = new MaintenanceLog(
            workspaceId: Guid.NewGuid(),
            clientId: Guid.NewGuid(),
            title: "Upgrade PostgreSQL driver and apply security patches",
            category: MaintenanceCategory.SecurityPatch,
            description: "Routine monthly security patch window.",
            performedAtUtc: performedAt,
            status: MaintenanceLogStatus.InProgress,
            visibleToClient: true);

        log.Status.Should().Be(MaintenanceLogStatus.InProgress);
        log.CompletedAtUtc.Should().BeNull();

        log.Complete("Updated Npgsql to 8.0.11 and verified zero errors across health checks.", 45, completedAt);

        log.Status.Should().Be(MaintenanceLogStatus.Completed);
        log.CompletedAtUtc.Should().Be(completedAt);
        log.TimeSpentMinutes.Should().Be(45);
        log.WorkPerformed.Should().Contain("Npgsql");
    }
}
