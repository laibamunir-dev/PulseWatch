using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Infrastructure.Monitoring;

public sealed class SsrfSafeSslCertificateInspector : ISslCertificateInspector
{
    private static readonly TimeSpan InspectionTimeout = TimeSpan.FromSeconds(10);

    public async Task<SslInspectionResult> InspectAsync(string url, CancellationToken ct)
    {
        var checkedAtUtc = DateTime.UtcNow;

        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
        {
            return new SslInspectionResult(
                false, null, null, null, null, "URL is not a valid HTTPS endpoint.", checkedAtUtc);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(InspectionTimeout);

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host, timeoutCts.Token);
            if (addresses.Length == 0)
            {
                return new SslInspectionResult(false, null, null, null, null, "DNS resolution returned no IP addresses.", checkedAtUtc);
            }

            if (addresses.Any(SsrfGuard.IsRestrictedIp))
            {
                return new SslInspectionResult(false, null, null, null, null, "SSRF blocked: host resolved to a restricted IP address.", checkedAtUtc);
            }

            using var tcpClient = new TcpClient();
            await tcpClient.ConnectAsync(addresses, uri.Port, timeoutCts.Token);

            SslPolicyErrors capturedPolicyErrors = SslPolicyErrors.None;
            string? issuer = null;
            string? subject = null;
            DateTime? validFromUtc = null;
            DateTime? expiresAtUtc = null;

            await using var sslStream = new SslStream(
                tcpClient.GetStream(),
                leaveInnerStreamOpen: false,
                userCertificateValidationCallback: (_, certificate, _, policyErrors) =>
                {
                    capturedPolicyErrors = policyErrors;
                    if (certificate is not null)
                    {
                        using var cert2 = new X509Certificate2(certificate);
                        issuer = cert2.Issuer;
                        subject = cert2.Subject;
                        validFromUtc = cert2.NotBefore.ToUniversalTime();
                        expiresAtUtc = cert2.NotAfter.ToUniversalTime();
                    }

                    // Return true so the handshake finishes and we can return rich cert details + exact policy errors
                    return true;
                });

            await sslStream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions
            {
                TargetHost = uri.Host
            }, timeoutCts.Token);

            var isNotExpired = expiresAtUtc.HasValue && expiresAtUtc.Value > checkedAtUtc;
            var isValid = capturedPolicyErrors == SslPolicyErrors.None && isNotExpired;
            var error = isValid
                ? null
                : capturedPolicyErrors != SslPolicyErrors.None
                    ? $"SSL policy errors: {capturedPolicyErrors}"
                    : "SSL certificate has expired.";

            return new SslInspectionResult(
                isValid,
                issuer,
                subject,
                validFromUtc,
                expiresAtUtc,
                error,
                checkedAtUtc);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new SslInspectionResult(false, null, null, null, null, "TLS handshake timed out.", checkedAtUtc);
        }
        catch (Exception ex)
        {
            return new SslInspectionResult(false, null, null, null, null, $"TLS inspection failed: {ex.Message}", checkedAtUtc);
        }
    }
}
