using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Common.Diagnostics;

public sealed record DiagnosticRecommendation(string Summary, string SuggestedAction);

public static class FailureDiagnosticAdvisor
{
    public static DiagnosticRecommendation Build(
        FailureType failureType,
        int? statusCode,
        int responseTimeMs,
        string? rawDetail)
    {
        return failureType switch
        {
            FailureType.DnsFailure => new DiagnosticRecommendation(
                $"DNS resolution failed ({rawDetail ?? "host not found"}).",
                "Verify domain DNS A/AAAA/CNAME records, check domain expiration, and confirm nameserver propagation."),

            FailureType.ConnectionTimeout => new DiagnosticRecommendation(
                $"Connection timed out after {responseTimeMs} ms.",
                "Inspect origin server CPU/memory load, firewall rules, database connection pool exhaustion, or upstream reverse proxy timeouts."),

            FailureType.ConnectionRefused => new DiagnosticRecommendation(
                "Target server actively refused the TCP connection.",
                "Confirm the web server or container process is running and listening on the expected port."),

            FailureType.SslError => new DiagnosticRecommendation(
                $"TLS/SSL handshake or certificate validation failed ({rawDetail ?? "invalid certificate"}).",
                "Check certificate expiration date, intermediate chain completeness, and hostname SAN match."),

            FailureType.Http5xx => new DiagnosticRecommendation(
                $"Server returned HTTP {statusCode} in {responseTimeMs} ms.",
                statusCode switch
                {
                    502 => "Bad Gateway: Inspect upstream application logs and reverse proxy (Nginx/Caddy/Cloudflare) connectivity.",
                    503 => "Service Unavailable: Check deployment health, autoscaling capacity, or active maintenance mode.",
                    504 => "Gateway Timeout: Investigate slow database queries or blocked external API calls.",
                    _ => "Inspect application error logs, recent deployments, and unhandled exceptions on the server."
                }),

            FailureType.Http4xx => new DiagnosticRecommendation(
                $"Unexpected client HTTP status {statusCode} returned.",
                statusCode switch
                {
                    401 or 403 => "Endpoint requires authentication or blocked the monitoring user-agent/WAF rule.",
                    404 => "Monitored route returned 404 Not Found. Confirm the URL path wasn't renamed in a recent deployment.",
                    429 => "Rate limit hit. Allowlist PulseWatch requests or increase the monitor check interval.",
                    _ => "Verify the configured HTTP method, URL path, and expected status code."
                }),

            FailureType.KeywordMismatch => new DiagnosticRecommendation(
                $"HTTP {statusCode} succeeded, but the expected keyword was not found in the response body.",
                "Page may be rendering an error template, maintenance banner, or broken frontend bundle. Inspect live response body."),

            FailureType.SsrfBlocked => new DiagnosticRecommendation(
                "Target resolved to a restricted private or loopback network address.",
                "Only publicly routable HTTP/HTTPS endpoints can be monitored."),

            _ => new DiagnosticRecommendation(
                rawDetail ?? "Monitor check failed due to an unexpected network or application error.",
                "Review recent deployments and server logs for anomalies.")
        };
    }
}
