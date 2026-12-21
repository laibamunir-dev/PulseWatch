using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Retry;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Infrastructure.Monitoring;

namespace PulseWatch.Infrastructure.Alerting;

public sealed class AlertNotificationDispatcher : IAlertNotificationDispatcher
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly SmtpOptions _smtpOptions;
    private readonly ILogger<AlertNotificationDispatcher> _logger;

    public AlertNotificationDispatcher(
        IServiceScopeFactory scopeFactory,
        IOptions<SmtpOptions> smtpOptions,
        ILogger<AlertNotificationDispatcher> logger)
    {
        _scopeFactory = scopeFactory;
        _smtpOptions = smtpOptions.Value;
        _logger = logger;
    }

    public async Task DispatchMatchingAlertsAsync(AlertDispatchPayload payload, CancellationToken ct)
    {
        using var scope = _scopeFactory.CreateScope();
        var channelRepo = scope.ServiceProvider.GetRequiredService<IAlertChannelRepository>();
        var unitOfWork = scope.ServiceProvider.GetRequiredService<IUnitOfWork>();

        var channels = await channelRepo.GetMatchingChannelsAsync(
            payload.WorkspaceId,
            payload.ClientId,
            payload.EventType,
            ct);

        if (channels.Count == 0)
        {
            return;
        }

        foreach (var channel in channels)
        {
            var result = await SendToChannelAsync(channel, payload, ct);

            await channelRepo.AddDeliveryLogAsync(new AlertDeliveryLog(
                payload.WorkspaceId,
                channel.Id,
                payload.MonitorId,
                payload.IncidentId,
                payload.EventType,
                result.IsSuccess,
                result.AttemptCount,
                result.HttpStatusCode,
                result.ErrorMessage,
                DateTime.UtcNow), ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    public Task<AlertDeliveryResult> SendToChannelAsync(
        AlertChannel channel,
        AlertDispatchPayload payload,
        CancellationToken ct)
    {
        return channel.ChannelType switch
        {
            AlertChannelType.Email => SendEmailAsync(channel, payload, ct),
            AlertChannelType.Discord => SendWebhookWithPollyAsync(channel, BuildDiscordPayload(payload), payload.EventType, ct),
            AlertChannelType.Slack => SendWebhookWithPollyAsync(channel, BuildSlackPayload(payload), payload.EventType, ct),
            AlertChannelType.Webhook => SendWebhookWithPollyAsync(channel, BuildCustomWebhookPayload(payload), payload.EventType, ct),
            _ => Task.FromResult(new AlertDeliveryResult(false, 1, null, $"Unsupported channel type: {channel.ChannelType}"))
        };
    }

    private async Task<AlertDeliveryResult> SendWebhookWithPollyAsync(
        AlertChannel channel,
        string jsonPayload,
        AlertEventType eventType,
        CancellationToken ct)
    {
        var attempts = 0;

        var pipeline = new ResiliencePipelineBuilder<HttpResponseMessage>()
            .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
            {
                MaxRetryAttempts = 3,
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Exponential,
                UseJitter = true,
                ShouldHandle = new PredicateBuilder<HttpResponseMessage>()
                    .Handle<HttpRequestException>()
                    .Handle<TaskCanceledException>()
                    .HandleResult(r => (int)r.StatusCode >= 500 || r.StatusCode == HttpStatusCode.TooManyRequests),
                OnRetry = args =>
                {
                    _logger.LogWarning(
                        "Retrying alert webhook delivery to channel {ChannelName} (attempt {Attempt}).",
                        channel.Name, args.AttemptNumber + 1);
                    return ValueTask.CompletedTask;
                }
            })
            .Build();

        using var handler = CreateSsrfSafeHandler();
        using var httpClient = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };

        try
        {
            using var response = await pipeline.ExecuteAsync(async token =>
            {
                attempts++;
                using var request = new HttpRequestMessage(HttpMethod.Post, channel.Target)
                {
                    Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json")
                };

                request.Headers.UserAgent.ParseAdd("PulseWatch-Alerts/1.0");
                request.Headers.Add("X-PulseWatch-Event", eventType.ToString());

                if (channel.ChannelType == AlertChannelType.Webhook && !string.IsNullOrWhiteSpace(channel.SigningSecret))
                {
                    var signature = ComputeHmacSha256Signature(jsonPayload, channel.SigningSecret);
                    request.Headers.Add("X-PulseWatch-Signature", $"sha256={signature}");
                }

                return await httpClient.SendAsync(request, token);
            }, ct);

            var statusCode = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                return new AlertDeliveryResult(true, attempts, statusCode, null);
            }

            return new AlertDeliveryResult(false, attempts, statusCode, $"Webhook endpoint returned HTTP {statusCode}.");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Alert webhook delivery failed for channel {ChannelName} after {Attempts} attempts.", channel.Name, attempts);
            return new AlertDeliveryResult(false, Math.Max(1, attempts), null, ex.Message);
        }
    }

    private async Task<AlertDeliveryResult> SendEmailAsync(
        AlertChannel channel,
        AlertDispatchPayload payload,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(_smtpOptions.Host))
        {
            _logger.LogInformation(
                "[DEV EMAIL FALLBACK] To: {Target} | Subject: {Title} | Summary: {Summary}",
                channel.Target, payload.Title, payload.Summary);
            return new AlertDeliveryResult(true, 1, null, "SMTP host not configured; logged in development mode.");
        }

        var attempts = 0;
        var pipeline = new ResiliencePipelineBuilder()
            .AddRetry(new RetryStrategyOptions
            {
                MaxRetryAttempts = 2,
                Delay = TimeSpan.FromSeconds(1),
                BackoffType = DelayBackoffType.Exponential,
                ShouldHandle = new PredicateBuilder().Handle<SmtpException>()
            })
            .Build();

        try
        {
            await pipeline.ExecuteAsync(async token =>
            {
                attempts++;
                using var client = new SmtpClient(_smtpOptions.Host, _smtpOptions.Port)
                {
                    EnableSsl = _smtpOptions.EnableSsl
                };

                if (!string.IsNullOrWhiteSpace(_smtpOptions.Username))
                {
                    client.Credentials = new NetworkCredential(_smtpOptions.Username, _smtpOptions.Password);
                }

                using var message = new MailMessage(
                    new MailAddress(_smtpOptions.FromEmail, _smtpOptions.FromName),
                    new MailAddress(channel.Target))
                {
                    Subject = $"[PulseWatch] {payload.Title}",
                    Body = $"""
                        Monitor: {payload.MonitorName}
                        URL: {payload.MonitorUrl}
                        Event: {payload.EventType}
                        Time (UTC): {payload.OccurredAtUtc:yyyy-MM-dd HH:mm:ss} UTC

                        Diagnostics:
                        {payload.Summary}

                        Suggested Next Step:
                        {payload.SuggestedAction}
                        """,
                    IsBodyHtml = false
                };

                await client.SendMailAsync(message, token);
            }, ct);

            return new AlertDeliveryResult(true, attempts, null, null);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SMTP email delivery failed for {Target}.", channel.Target);
            return new AlertDeliveryResult(false, Math.Max(1, attempts), null, ex.Message);
        }
    }

    public static string ComputeHmacSha256Signature(string payload, string secret)
    {
        var keyBytes = Encoding.UTF8.GetBytes(secret);
        var payloadBytes = Encoding.UTF8.GetBytes(payload);
        var hash = HMACSHA256.HashData(keyBytes, payloadBytes);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static string BuildDiscordPayload(AlertDispatchPayload p)
    {
        var color = p.EventType switch
        {
            AlertEventType.MonitorDown => 0xEF4444,
            AlertEventType.MonitorRecovered => 0x22C55E,
            AlertEventType.SslExpiring => 0xF59E0B,
            _ => 0x3B82F6
        };

        var body = new
        {
            embeds = new[]
            {
                new
                {
                    title = p.Title,
                    description = p.Summary,
                    color,
                    timestamp = p.OccurredAtUtc.ToString("O"),
                    fields = new[]
                    {
                        new { name = "Monitor", value = p.MonitorName, inline = true },
                        new { name = "URL", value = p.MonitorUrl, inline = true },
                        new { name = "Suggested Action", value = p.SuggestedAction, inline = false }
                    }
                }
            }
        };

        return JsonSerializer.Serialize(body);
    }

    private static string BuildSlackPayload(AlertDispatchPayload p)
    {
        var icon = p.EventType switch
        {
            AlertEventType.MonitorDown => ":red_circle:",
            AlertEventType.MonitorRecovered => ":large_green_circle:",
            AlertEventType.SslExpiring => ":warning:",
            _ => ":information_source:"
        };

        var body = new
        {
            text = $"{icon} *{p.Title}*\n*Monitor:* {p.MonitorName} ({p.MonitorUrl})\n*Diagnostics:* {p.Summary}\n*Suggested Action:* {p.SuggestedAction}"
        };

        return JsonSerializer.Serialize(body);
    }

    private static string BuildCustomWebhookPayload(AlertDispatchPayload p) =>
        JsonSerializer.Serialize(new
        {
            @event = p.EventType.ToString(),
            title = p.Title,
            workspaceId = p.WorkspaceId,
            clientId = p.ClientId,
            monitorId = p.MonitorId,
            incidentId = p.IncidentId,
            monitorName = p.MonitorName,
            monitorUrl = p.MonitorUrl,
            summary = p.Summary,
            suggestedAction = p.SuggestedAction,
            occurredAtUtc = p.OccurredAtUtc
        });

    private static SocketsHttpHandler CreateSsrfSafeHandler() => new()
    {
        AllowAutoRedirect = false,
        ConnectCallback = async (context, token) =>
        {
            var addresses = await Dns.GetHostAddressesAsync(context.DnsEndPoint.Host, token);
            if (addresses.Length == 0 || addresses.Any(SsrfGuard.IsRestrictedIp))
            {
                throw new InvalidOperationException("SSRF blocked: alert webhook resolved to a restricted IP address.");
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
        }
    };
}
