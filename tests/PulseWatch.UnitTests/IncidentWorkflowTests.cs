using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class IncidentWorkflowTests
{
    [Fact]
    public void Incident_ShouldRecordTimelineAcrossLifecycle_AndRejectChangesAfterResolved()
    {
        var startedAt = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
        var devId = Guid.NewGuid();
        var ownerId = Guid.NewGuid();

        var incident = new Incident(
            workspaceId: Guid.NewGuid(),
            monitorId: Guid.NewGuid(),
            failureType: FailureType.Http5xx,
            diagnosticSummary: "Server returned HTTP 502 in 420 ms.",
            suggestedAction: "Inspect upstream proxy logs.",
            startedAtUtc: startedAt,
            httpStatusCode: 502,
            responseTimeMs: 420,
            previousSuccessfulCheckAtUtc: startedAt.AddMinutes(-5));

        incident.Status.Should().Be(IncidentStatus.Open);
        incident.TimelineEvents.Should().ContainSingle(e => e.EventType == IncidentEventType.Opened);

        incident.AssignTo(devId, "Ali Raza", ownerId, "Laiba Munir", startedAt.AddMinutes(2));
        incident.AssignedToUserId.Should().Be(devId);
        incident.AssignedToName.Should().Be("Ali Raza");

        var (investigatingChanged, _) = incident.UpdateStatus(
            IncidentStatus.Investigating, "Checking Nginx upstream container", devId, "Ali Raza", startedAt.AddMinutes(3));
        investigatingChanged.Should().BeTrue();
        incident.Status.Should().Be(IncidentStatus.Investigating);

        incident.AddNote("Restarted backend container after OOM kill.", devId, "Ali Raza", startedAt.AddMinutes(7));

        var (resolvedChanged, _) = incident.UpdateStatus(
            IncidentStatus.Resolved, "Service stable after memory limit increase.", devId, "Ali Raza", startedAt.AddMinutes(10));
        resolvedChanged.Should().BeTrue();
        incident.Status.Should().Be(IncidentStatus.Resolved);
        incident.GetDurationSeconds(startedAt.AddMinutes(30)).Should().Be(600);
        incident.TimelineEvents.Should().HaveCount(5);

        // Cannot transition once resolved
        var (reopenChanged, _) = incident.UpdateStatus(
            IncidentStatus.Investigating, "Attempt after close", devId, "Ali Raza", startedAt.AddMinutes(12));
        reopenChanged.Should().BeFalse();
    }

    [Fact]
    public void AutoResolve_ShouldResolveIncidentAndAppendAutoResolvedEvent()
    {
        var startedAt = new DateTime(2026, 12, 21, 11, 0, 0, DateTimeKind.Utc);
        var incident = new Incident(
            Guid.NewGuid(), Guid.NewGuid(), FailureType.ConnectionTimeout, "Timed out", "Check load", startedAt);

        incident.AutoResolve(startedAt.AddMinutes(4), responseTimeMs: 185);

        incident.Status.Should().Be(IncidentStatus.Resolved);
        incident.ResolvedAtUtc.Should().Be(startedAt.AddMinutes(4));
        incident.TimelineEvents.Should().Contain(e =>
            e.EventType == IncidentEventType.AutoResolved && e.Message.Contains("185 ms"));
    }
}
