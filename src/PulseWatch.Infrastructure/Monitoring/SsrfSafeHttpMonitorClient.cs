using System.Diagnostics;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Infrastructure.Monitoring;

public sealed class SsrfSafeHttpMonitorClient : IMonitorHttpChecker
{
    private const int MaxKeywordBodyBytes = 512 * 1024; // 512 KB cap to prevent OOM on large pages

    public async Task<HttpMonitorCheckResult> ExecuteCheckAsync(MonitorTarget monitor, CancellationToken ct)
    {
        var checkedAtUtc = DateTime.UtcNow;
        var stopwatch = Stopwatch.StartNew();
        DateTime? sslExpiresAtUtc = null;
        var ssrfBlocked = false;

        using var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5,
            PooledConnectionLifetime = TimeSpan.FromMinutes(1),
            ConnectCallback = async (context, token) =>
            {
                var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
                if (addresses.Length == 0)
                {
                    throw new SocketException((int)SocketError.HostNotFound);
                }

                if (addresses.Any(SsrfGuard.IsRestrictedIp))
                {
                    ssrfBlocked = true;
                    throw new InvalidOperationException("SSRF blocked: target resolved to a restricted IP address.");
                }

                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            },
            SslOptions = new SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, certificate, _, sslPolicyErrors) =>
                {
                    if (certificate is not null)
                    {
                        using var cert2 = new X509Certificate2(certificate);
                        sslExpiresAtUtc = cert2.NotAfter.ToUniversalTime();
                    }

                    return sslPolicyErrors == SslPolicyErrors.None;
                }
            }
        };

        using var httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(monitor.TimeoutSeconds)
        };
        httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("PulseWatch-Monitor/1.0 (+https://pulsewatch.dev)");

        using var request = new HttpRequestMessage(new HttpMethod(monitor.HttpMethod), monitor.Url);

        try
        {
            using var response = await httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            var statusCode = (int)response.StatusCode;

            string? bodySnippet = null;
            if (monitor.MonitorType == MonitorType.Keyword && !string.IsNullOrWhiteSpace(monitor.ExpectedKeyword))
            {
                bodySnippet = await ReadBoundedStringAsync(response.Content, MaxKeywordBodyBytes, ct);
            }

            stopwatch.Stop();
            var elapsedMs = (int)stopwatch.ElapsedMilliseconds;

            if (statusCode != monitor.ExpectedStatusCode)
            {
                var failureType = statusCode switch
                {
                    >= 500 => FailureType.Http5xx,
                    >= 400 => FailureType.Http4xx,
                    _ => FailureType.UnexpectedError
                };

                return new HttpMonitorCheckResult(
                    IsSuccess: false,
                    StatusCode: statusCode,
                    ResponseTimeMs: elapsedMs,
                    FailureType: failureType,
                    DiagnosticMessage: $"Expected HTTP {monitor.ExpectedStatusCode} but received HTTP {statusCode} ({response.ReasonPhrase}).",
                    SslExpiresAtUtc: sslExpiresAtUtc,
                    CheckedAtUtc: checkedAtUtc);
            }

            if (monitor.MonitorType == MonitorType.Keyword
                && !string.IsNullOrWhiteSpace(monitor.ExpectedKeyword)
                && (bodySnippet is null || !bodySnippet.Contains(monitor.ExpectedKeyword, StringComparison.OrdinalIgnoreCase)))
            {
                return new HttpMonitorCheckResult(
                    IsSuccess: false,
                    StatusCode: statusCode,
                    ResponseTimeMs: elapsedMs,
                    FailureType: FailureType.KeywordMismatch,
                    DiagnosticMessage: $"Expected keyword \"{monitor.ExpectedKeyword}\" was not found in response body.",
                    SslExpiresAtUtc: sslExpiresAtUtc,
                    CheckedAtUtc: checkedAtUtc);
            }

            return new HttpMonitorCheckResult(
                IsSuccess: true,
                StatusCode: statusCode,
                ResponseTimeMs: elapsedMs,
                FailureType: FailureType.None,
                DiagnosticMessage: null,
                SslExpiresAtUtc: sslExpiresAtUtc,
                CheckedAtUtc: checkedAtUtc);
        }
        catch (Exception ex) when (ssrfBlocked)
        {
            stopwatch.Stop();
            return new HttpMonitorCheckResult(
                false, null, (int)stopwatch.ElapsedMilliseconds, FailureType.SsrfBlocked, ex.Message, sslExpiresAtUtc, checkedAtUtc);
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            stopwatch.Stop();
            return new HttpMonitorCheckResult(
                false, null, (int)stopwatch.ElapsedMilliseconds, FailureType.ConnectionTimeout,
                $"Request timed out after {monitor.TimeoutSeconds}s.", sslExpiresAtUtc, checkedAtUtc);
        }
        catch (HttpRequestException ex)
        {
            stopwatch.Stop();
            var (failureType, detail) = ClassifyHttpRequestException(ex);
            return new HttpMonitorCheckResult(
                false, null, (int)stopwatch.ElapsedMilliseconds, failureType, detail, sslExpiresAtUtc, checkedAtUtc);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            return new HttpMonitorCheckResult(
                false, null, (int)stopwatch.ElapsedMilliseconds, FailureType.UnexpectedError, ex.Message, sslExpiresAtUtc, checkedAtUtc);
        }
    }

    private static (FailureType Type, string Detail) ClassifyHttpRequestException(HttpRequestException ex)
    {
        if (ex.InnerException is AuthenticationException authEx)
        {
            return (FailureType.SslError, authEx.Message);
        }

        if (ex.InnerException is SocketException socketEx)
        {
            return socketEx.SocketErrorCode switch
            {
                SocketError.HostNotFound or SocketError.TryAgain or SocketError.NoData =>
                    (FailureType.DnsFailure, $"DNS lookup failed: {socketEx.Message}"),
                SocketError.ConnectionRefused =>
                    (FailureType.ConnectionRefused, "TCP connection refused by target host."),
                SocketError.TimedOut =>
                    (FailureType.ConnectionTimeout, "TCP connection timed out."),
                _ => (FailureType.UnexpectedError, socketEx.Message)
            };
        }

        if (ex.HttpRequestError == HttpRequestError.NameResolutionError)
        {
            return (FailureType.DnsFailure, ex.Message);
        }

        if (ex.HttpRequestError == HttpRequestError.SecureConnectionError)
        {
            return (FailureType.SslError, ex.Message);
        }

        return (FailureType.UnexpectedError, ex.Message);
    }

    private static async Task<string> ReadBoundedStringAsync(HttpContent content, int maxBytes, CancellationToken ct)
    {
        await using var stream = await content.ReadAsStreamAsync(ct);
        var buffer = new byte[maxBytes];
        var totalRead = 0;

        while (totalRead < maxBytes)
        {
            var bytesRead = await stream.ReadAsync(buffer.AsMemory(totalRead, maxBytes - totalRead), ct);
            if (bytesRead == 0)
            {
                break;
            }
            totalRead += bytesRead;
        }

        return System.Text.Encoding.UTF8.GetString(buffer, 0, totalRead);
    }
}
