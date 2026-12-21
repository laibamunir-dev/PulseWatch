using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Domain.Policies;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class PlanQuotaTests
{
    [Fact]
    public void PlanCatalog_ShouldIncreaseLimitsAcrossTiers()
    {
        var free = PlanCatalog.GetLimits(WorkspacePlan.Free);
        var freelancer = PlanCatalog.GetLimits(WorkspacePlan.Freelancer);
        var agency = PlanCatalog.GetLimits(WorkspacePlan.Agency);

        free.MaxMonitors.Should().BeLessThan(freelancer.MaxMonitors);
        freelancer.MaxMonitors.Should().BeLessThan(agency.MaxMonitors);
        agency.MinIntervalSeconds.Should().BeLessThanOrEqualTo(free.MinIntervalSeconds);
        PlanCatalog.GetAll().Should().HaveCount(3);
    }

    [Fact]
    public void Workspace_ChangePlan_UpdatesPlanStatusAndPeriodEnd()
    {
        var workspace = new Workspace("Nova Web Agency", "nova-web");
        workspace.Plan.Should().Be(WorkspacePlan.Free);
        workspace.CurrentPeriodEndsAtUtc.Should().BeNull();

        workspace.ChangePlan(WorkspacePlan.Agency, SubscriptionStatus.Active, "cus_stripe_123");

        workspace.Plan.Should().Be(WorkspacePlan.Agency);
        workspace.BillingCustomerId.Should().Be("cus_stripe_123");
        workspace.CurrentPeriodEndsAtUtc.Should().NotBeNull();

        workspace.ChangePlan(WorkspacePlan.Free);
        workspace.Plan.Should().Be(WorkspacePlan.Free);
        workspace.CurrentPeriodEndsAtUtc.Should().BeNull();
    }
}
