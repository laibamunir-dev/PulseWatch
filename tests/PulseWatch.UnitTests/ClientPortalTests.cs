using FluentAssertions;
using PulseWatch.Domain.Entities;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class ClientPortalTests
{
    [Fact]
    public void ClientPortal_EnableRegenerateAndDisable_EnforcesTokenAccess()
    {
        var client = new Client(Guid.NewGuid(), "Karachi Dental Clinic", "owner@kdc.pk");

        client.IsPortalEnabled.Should().BeFalse();
        client.CanAccessPortal("anything").Should().BeFalse();

        client.EnablePortal();
        client.IsPortalEnabled.Should().BeTrue();
        client.PortalSlug.Should().Be("karachi-dental-clinic");
        client.PortalAccessToken.Should().NotBeNullOrWhiteSpace();

        var initialToken = client.PortalAccessToken!;
        client.CanAccessPortal(initialToken).Should().BeTrue();
        client.CanAccessPortal("invalid-token").Should().BeFalse();

        var rotatedToken = client.RegeneratePortalToken();
        rotatedToken.Should().NotBe(initialToken);
        client.CanAccessPortal(initialToken).Should().BeFalse();
        client.CanAccessPortal(rotatedToken).Should().BeTrue();

        client.DisablePortal();
        client.CanAccessPortal(rotatedToken).Should().BeFalse();
    }
}
