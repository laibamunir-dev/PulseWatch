using FluentAssertions;
using PulseWatch.Application.Common.Diagnostics;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class DeploymentCorrelationTests
{
    [Fact]
    public void Evaluate_ReturnsHighConfidence_WhenOutageOccursWithin15MinutesOfDeployment()
    {
        var deployTime = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
        var incidentTime = deployTime.AddMinutes(6);

        var deployment = new DeploymentEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "laibamunir-dev/client-store",
            "production",
            "a1b2c3d4e5f67890",
            deployTime,
            DeploymentSource.GitHubWebhook,
            "Fix checkout tax calculation",
            "Laiba Munir",
            "main");

        var result = DeploymentCorrelator.Evaluate(deployment, incidentTime);

        result.Should().NotBeNull();
        result!.Confidence.Should().Be("High");
        result.MinutesSinceDeployment.Should().Be(6);
        result.Summary.Should().Contain("a1b2c3d");
        result.Summary.Should().Contain("Laiba Munir");
    }

    [Fact]
    public void Evaluate_ReturnsMediumConfidenceBetween16And45Minutes_AndNullOutsideWindow()
    {
        var deployTime = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
        var deployment = new DeploymentEvent(
            Guid.NewGuid(), Guid.NewGuid(), "org/app", "production", "deadbeef1234", deployTime);

        var medium = DeploymentCorrelator.Evaluate(deployment, deployTime.AddMinutes(30));
        medium.Should().NotBeNull();
        medium!.Confidence.Should().Be("Medium");

        var tooLate = DeploymentCorrelator.Evaluate(deployment, deployTime.AddMinutes(60));
        tooLate.Should().BeNull();

        var afterIncident = DeploymentCorrelator.Evaluate(deployment, deployTime.AddMinutes(-5));
        afterIncident.Should().BeNull();
    }

    [Fact]
    public void GitHubWebhookConfig_VerifiesValidHmacSha256Signature_AndRejectsTamperedPayload()
    {
        var config = new GitHubWebhookConfig(Guid.NewGuid(), Guid.NewGuid(), "laibamunir-dev/client-store");
        var payload = "{\"action\":\"created\",\"deployment\":{\"sha\":\"abc1234\"}}";
        var validSig = "sha256=" + GitHubWebhookConfig.ComputeSignatureHex(payload, config.WebhookSecret);

        config.VerifySignature(payload, validSig).Should().BeTrue();
        config.VerifySignature(payload + " ", validSig).Should().BeFalse();
        config.VerifySignature(payload, "sha256=invalid").Should().BeFalse();
    }
}
