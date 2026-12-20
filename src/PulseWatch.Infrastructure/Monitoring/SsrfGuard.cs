using System.Net;
using System.Net.Sockets;
using PulseWatch.Application.Abstractions;

namespace PulseWatch.Infrastructure.Monitoring;

public static class SsrfGuard
{
    public static bool IsRestrictedIp(IPAddress ipAddress)
    {
        if (ipAddress.IsIPv4MappedToIPv6)
        {
            ipAddress = ipAddress.MapToIPv4();
        }

        if (IPAddress.IsLoopback(ipAddress))
        {
            return true;
        }

        var bytes = ipAddress.GetAddressBytes();

        if (ipAddress.AddressFamily == AddressFamily.InterNetwork)
        {
            // 0.0.0.0/8 (Current network / unspecified)
            if (bytes[0] == 0) return true;
            // 10.0.0.0/8 (RFC1918 private)
            if (bytes[0] == 10) return true;
            // 100.64.0.0/10 (Carrier-grade NAT)
            if (bytes[0] == 100 && bytes[1] >= 64 && bytes[1] <= 127) return true;
            // 127.0.0.0/8 (Loopback)
            if (bytes[0] == 127) return true;
            // 169.254.0.0/16 (Link-local & cloud metadata 169.254.169.254)
            if (bytes[0] == 169 && bytes[1] == 254) return true;
            // 172.16.0.0/12 (RFC1918 private)
            if (bytes[0] == 172 && bytes[1] >= 16 && bytes[1] <= 31) return true;
            // 192.168.0.0/16 (RFC1918 private)
            if (bytes[0] == 192 && bytes[1] == 168) return true;
            // 224.0.0.0/4 (Multicast) and 240.0.0.0/4 (Reserved/Broadcast)
            if (bytes[0] >= 224) return true;

            return false;
        }

        if (ipAddress.AddressFamily == AddressFamily.InterNetworkV6)
        {
            if (ipAddress.Equals(IPAddress.IPv6None) || ipAddress.Equals(IPAddress.IPv6Any))
            {
                return true;
            }

            if (ipAddress.IsIPv6LinkLocal || ipAddress.IsIPv6Multicast || ipAddress.IsIPv6SiteLocal)
            {
                return true;
            }

            // fc00::/7 (Unique Local Address)
            if ((bytes[0] & 0xFE) == 0xFC)
            {
                return true;
            }
        }

        return false;
    }
}

public sealed class SsrfUrlValidator : ISsrfUrlValidator
{
    public async Task<(bool IsAllowed, string? Reason)> ValidateUrlAsync(string url, CancellationToken ct)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return (false, "Invalid absolute URL.");
        }

        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
        {
            return (false, "Only HTTP and HTTPS schemes are allowed.");
        }

        if (string.Equals(uri.Host, "localhost", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".local", StringComparison.OrdinalIgnoreCase)
            || uri.Host.EndsWith(".internal", StringComparison.OrdinalIgnoreCase))
        {
            return (false, "Local or internal hostnames are not permitted.");
        }

        if (IPAddress.TryParse(uri.Host, out var literalIp))
        {
            return SsrfGuard.IsRestrictedIp(literalIp)
                ? (false, "Monitoring private, loopback, or link-local IP addresses is blocked.")
                : (true, null);
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(uri.Host, ct);
            if (addresses.Length == 0)
            {
                return (false, "Hostname could not be resolved via DNS.");
            }

            if (addresses.Any(SsrfGuard.IsRestrictedIp))
            {
                return (false, "Hostname resolves to a restricted internal or loopback IP address.");
            }

            return (true, null);
        }
        catch (SocketException)
        {
            // Allow saving monitors whose DNS is temporarily unreachable so outage monitoring still works;
            // ConnectCallback still enforces SSRF checks on every live socket connection.
            return (true, null);
        }
    }
}
