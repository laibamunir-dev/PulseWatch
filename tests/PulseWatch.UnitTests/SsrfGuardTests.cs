using System.Net;
using FluentAssertions;
using PulseWatch.Infrastructure.Monitoring;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class SsrfGuardTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("127.0.0.53")]
    [InlineData("10.0.0.1")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.254")]
    [InlineData("192.168.1.1")]
    [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")]
    [InlineData("0.0.0.0")]
    [InlineData("::1")]
    [InlineData("fc00::1")]
    [InlineData("fe80::1")]
    [InlineData("::ffff:127.0.0.1")]
    [InlineData("::ffff:169.254.169.254")]
    public void IsRestrictedIp_ShouldBlock_InternalLoopbackAndMetadataAddresses(string ip)
    {
        var parsed = IPAddress.Parse(ip);
        SsrfGuard.IsRestrictedIp(parsed).Should().BeTrue();
    }

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("8.8.8.8")]
    [InlineData("93.184.216.34")]
    [InlineData("2606:4700:4700::1111")]
    public void IsRestrictedIp_ShouldAllow_PublicRoutableAddresses(string ip)
    {
        var parsed = IPAddress.Parse(ip);
        SsrfGuard.IsRestrictedIp(parsed).Should().BeFalse();
    }
}
