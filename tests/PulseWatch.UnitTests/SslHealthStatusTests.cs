using FluentAssertions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class SslHealthStatusTests
{
    [Fact]
    public void GetSslHealthStatus_ShouldClassifyHttpAndHttpsCertificateStatesAccurately()
    {
        var now = new DateTime(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

        var httpMonitor = new MonitorTarget(Guid.NewGuid(), Guid.NewGuid(), "Plain HTTP", "http://example.com", MonitorType.Website);
        httpMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.NotApplicable);

        var httpsMonitor = new MonitorTarget(Guid.NewGuid(), Guid.NewGuid(), "Secure Site", "https://example.com", MonitorType.Website);
        httpsMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.Pending);

        httpsMonitor.RecordSslInspection(true, "Let's Encrypt", "CN=example.com", now.AddDays(-10), now.AddDays(60), null, now);
        httpsMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.Healthy);

        httpsMonitor.RecordSslInspection(true, "Let's Encrypt", "CN=example.com", now.AddDays(-70), now.AddDays(20), null, now);
        httpsMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.ExpiringSoon);

        httpsMonitor.RecordSslInspection(true, "Let's Encrypt", "CN=example.com", now.AddDays(-85), now.AddDays(5), null, now);
        httpsMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.Critical);

        httpsMonitor.RecordSslInspection(true, "Let's Encrypt", "CN=example.com", now.AddDays(-100), now.AddDays(-1), null, now);
        httpsMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.Expired);

        httpsMonitor.RecordSslInspection(false, "Self-Signed", "CN=example.com", now.AddDays(-1), now.AddDays(90), "RemoteCertificateChainErrors", now);
        httpsMonitor.GetSslHealthStatus(now).Should().Be(SslHealthStatus.Invalid);
    }
}
