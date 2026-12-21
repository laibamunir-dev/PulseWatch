using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Infrastructure.Alerting;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class AlertChannelTests
{
    [Fact]
    public void ShouldReceive_RespectsWorkspaceClientScopeAndPreferences()
    {
        var workspaceId = Guid.NewGuid();
        var clientA = Guid.NewGuid();
        var clientB = Guid.NewGuid();

        var clientChannel = new AlertChannel(
            workspaceId,
            clientA,
            "Client A Discord",
            AlertChannelType.Discord,
            "https://discord.com/api/webhooks/123/abc",
            notifyOnDown: true,
            notifyOnRecovery: false,
            notifyOnSslExpiry: true);

        clientChannel.ShouldReceive(workspaceId, clientA, AlertEventType.MonitorDown).Should().BeTrue();
        clientChannel.ShouldReceive(workspaceId, clientA, AlertEventType.MonitorRecovered).Should().BeFalse();
        clientChannel.ShouldReceive(workspaceId, clientA, AlertEventType.SslExpiring).Should().BeTrue();
        clientChannel.ShouldReceive(workspaceId, clientB, AlertEventType.MonitorDown).Should().BeFalse();
        clientChannel.ShouldReceive(Guid.NewGuid(), clientA, AlertEventType.MonitorDown).Should().BeFalse();
    }

    [Fact]
    public void ComputeHmacSha256Signature_IsDeterministicAndSecretSensitive()
    {
        var sig1 = AlertNotificationDispatcher.ComputeHmacSha256Signature("{\"event\":\"MonitorDown\"}", "secret-1");
        var sig2 = AlertNotificationDispatcher.ComputeHmacSha256Signature("{\"event\":\"MonitorDown\"}", "secret-1");
        var sig3 = AlertNotificationDispatcher.ComputeHmacSha256Signature("{\"event\":\"MonitorDown\"}", "secret-2");

        sig1.Should().Be(sig2);
        sig1.Should().NotBe(sig3);
        sig1.Should().HaveLength(64);
    }
}
