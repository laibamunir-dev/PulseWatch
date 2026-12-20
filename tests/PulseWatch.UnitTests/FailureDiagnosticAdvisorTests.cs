using FluentAssertions;
using PulseWatch.Application.Common.Diagnostics;
using PulseWatch.Domain.Enums;
using Xunit;

namespace PulseWatch.UnitTests;

public sealed class FailureDiagnosticAdvisorTests
{
    [Fact]
    public void Build_For502BadGateway_ReturnsUpstreamProxyGuidance()
    {
        var result = FailureDiagnosticAdvisor.Build(FailureType.Http5xx, 502, 430, null);

        result.Summary.Should().Contain("502");
        result.SuggestedAction.Should().Contain("Bad Gateway");
    }

    [Fact]
    public void Build_ForSslError_ReturnsCertificateGuidance()
    {
        var result = FailureDiagnosticAdvisor.Build(FailureType.SslError, null, 120, "Certificate expired");

        result.Summary.Should().Contain("Certificate expired");
        result.SuggestedAction.Should().Contain("certificate expiration");
    }

    [Fact]
    public void Build_ForKeywordMismatch_ReturnsBodyVerificationGuidance()
    {
        var result = FailureDiagnosticAdvisor.Build(FailureType.KeywordMismatch, 200, 210, null);

        result.Summary.Should().Contain("keyword");
        result.SuggestedAction.Should().Contain("response body");
    }
}
