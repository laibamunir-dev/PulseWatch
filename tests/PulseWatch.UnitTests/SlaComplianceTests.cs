using FluentAssertions;
using PulseWatch.Application.Common.Diagnostics;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class SlaComplianceTests
{
    [Fact]
    public void Evaluate_Computes30DayErrorBudgetAndComplianceAccurately()
    {
        // 30 days = 2,592,000s; 99.9% SLA allows 0.1% downtime = 2,592 seconds (~43.2 min)
        var compliant = SlaCalculator.Evaluate(
            targetPercent: 99.9,
            actualUptimePercent: 99.95,
            periodDays: 30,
            totalDowntimeSeconds: 1200);

        compliant.AllowedDowntimeSeconds.Should().Be(2592);
        compliant.RemainingErrorBudgetSeconds.Should().Be(1392);
        compliant.IsCompliant.Should().BeTrue();

        var breached = SlaCalculator.Evaluate(
            targetPercent: 99.9,
            actualUptimePercent: 99.70,
            periodDays: 30,
            totalDowntimeSeconds: 4000);

        breached.RemainingErrorBudgetSeconds.Should().Be(0);
        breached.IsCompliant.Should().BeFalse();
    }
}
