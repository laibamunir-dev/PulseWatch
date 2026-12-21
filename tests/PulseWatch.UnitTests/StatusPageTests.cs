using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class StatusPageTests
{
    [Fact]
    public void PrivateStatusPage_RequiresExactAccessToken()
    {
        var page = new StatusPage(
            Guid.NewGuid(),
            clientId: null,
            title: "Acme Client Status",
            slug: "Acme Client Status!",
            isPublic: false);

        page.Slug.Should().Be("acme-client-status");
        page.AccessToken.Should().NotBeNullOrWhiteSpace();
        page.CanAccess(null).Should().BeFalse();
        page.CanAccess("wrong-token").Should().BeFalse();
        page.CanAccess(page.AccessToken).Should().BeTrue();
    }

    [Fact]
    public void ComputeOverallState_PrioritizesMajorOutageThenDegradedThenOperational()
    {
        StatusPage.ComputeOverallState([MonitorStatus.Up, MonitorStatus.Paused])
            .Should().Be(StatusPageOverallState.Operational);

        StatusPage.ComputeOverallState([MonitorStatus.Up, MonitorStatus.Degraded])
            .Should().Be(StatusPageOverallState.Degraded);

        StatusPage.ComputeOverallState([MonitorStatus.Up, MonitorStatus.Degraded, MonitorStatus.Down])
            .Should().Be(StatusPageOverallState.MajorOutage);
    }
}
