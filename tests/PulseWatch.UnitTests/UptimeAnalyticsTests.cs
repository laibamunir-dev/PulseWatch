using FluentAssertions;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Features.Analytics;
using PulseWatch.Domain.Entities;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class UptimeAnalyticsTests
{
    [Fact]
    public void DailyUptimeSummary_CalculatesAccurateUptimePercentage()
    {
        var summary = new DailyUptimeSummary(
            Guid.NewGuid(),
            new DateOnly(2026, 12, 20),
            totalChecks: 1000,
            successfulChecks: 995,
            averageResponseTimeMs: 142.36,
            incidentCount: 1,
            totalDowntimeSeconds: 300);

        summary.UptimePercentage.Should().Be(99.5);
        summary.AverageResponseTimeMs.Should().Be(142.4);
    }

    [Fact]
    public void Aggregate_ComputesWeightedAverageLatencyAndOverallUptime()
    {
        var points = new List<DailyUptimePoint>
        {
            new(new DateOnly(2026, 12, 19), 100, 100, 100.0, 100.0, 0, 0),
            new(new DateOnly(2026, 12, 20), 100, 90, 90.0, 200.0, 1, 600)
        };

        var (uptimePct, totalChecks, failedChecks, avgMs, incidents, downtimeSec) =
            GetMonitorUptimeAnalyticsQueryHandler.Aggregate(points);

        uptimePct.Should().Be(95.0);
        totalChecks.Should().Be(200);
        failedChecks.Should().Be(10);
        avgMs.Should().Be(150.0);
        incidents.Should().Be(1);
        downtimeSec.Should().Be(600);
    }
}
