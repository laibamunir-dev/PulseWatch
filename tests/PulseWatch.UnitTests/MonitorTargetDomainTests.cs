using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class MonitorTargetDomainTests
{
    [Fact]
    public void RecordCheckResult_ShouldVerifyFailureBeforeOpeningIncident_AndResolveOnRecovery()
    {
        var monitor = new MonitorTarget(
            workspaceId: Guid.NewGuid(),
            clientId: Guid.NewGuid(),
            name: "Client Production API",
            url: "https://example.com/health",
            monitorType: MonitorType.Api,
            intervalSeconds: 60,
            failureThreshold: 2);

        var t0 = DateTime.UtcNow;

        // First failure -> Degraded + fast verification re-check, no incident yet
        var firstFail = monitor.RecordCheckResult(isSuccess: false, checkedAtUtc: t0, sslExpiresAtUtc: null);
        firstFail.ShouldOpenIncident.Should().BeFalse();
        firstFail.ShouldResolveIncident.Should().BeFalse();
        monitor.CurrentStatus.Should().Be(MonitorStatus.Degraded);
        monitor.ConsecutiveFailures.Should().Be(1);
        monitor.NextCheckAtUtc.Should().Be(t0.AddSeconds(15));

        // Second consecutive failure -> Confirmed Down, open incident
        var t1 = t0.AddSeconds(15);
        var secondFail = monitor.RecordCheckResult(isSuccess: false, checkedAtUtc: t1, sslExpiresAtUtc: null);
        secondFail.ShouldOpenIncident.Should().BeTrue();
        monitor.CurrentStatus.Should().Be(MonitorStatus.Down);
        monitor.ConsecutiveFailures.Should().Be(2);

        // Third consecutive failure -> Remains Down, do not open duplicate incident
        var t2 = t1.AddSeconds(60);
        var thirdFail = monitor.RecordCheckResult(isSuccess: false, checkedAtUtc: t2, sslExpiresAtUtc: null);
        thirdFail.ShouldOpenIncident.Should().BeFalse();
        monitor.CurrentStatus.Should().Be(MonitorStatus.Down);

        // Recovery -> Up, resolve open incident, reset consecutive failures
        var t3 = t2.AddSeconds(60);
        var recovery = monitor.RecordCheckResult(isSuccess: true, checkedAtUtc: t3, sslExpiresAtUtc: t3.AddDays(60));
        recovery.ShouldResolveIncident.Should().BeTrue();
        monitor.CurrentStatus.Should().Be(MonitorStatus.Up);
        monitor.ConsecutiveFailures.Should().Be(0);
        monitor.SslExpiresAtUtc.Should().Be(t3.AddDays(60));
    }
}
