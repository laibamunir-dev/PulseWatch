using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using PulseWatch.Application.Abstractions;
using PulseWatch.Domain.Entities;

namespace PulseWatch.Api.Auth;

public sealed class ApiKeyAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "ApiKey";
    public const string HeaderName = "X-Api-Key";

    private readonly IApiKeyRepository _apiKeys;
    private readonly IUnitOfWork _unitOfWork;

    public ApiKeyAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IApiKeyRepository apiKeys,
        IUnitOfWork unitOfWork)
        : base(options, logger, encoder)
    {
        _apiKeys = apiKeys;
        _unitOfWork = unitOfWork;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(HeaderName, out var headerValues))
        {
            return AuthenticateResult.NoResult();
        }

        var rawKey = headerValues.ToString().Trim();
        if (string.IsNullOrWhiteSpace(rawKey))
        {
            return AuthenticateResult.Fail("Empty API key header.");
        }

        var hash = ApiKey.HashKey(rawKey);
        var apiKey = await _apiKeys.GetByHashAsync(hash, Context.RequestAborted);
        var now = DateTime.UtcNow;

        if (apiKey is null || !apiKey.IsActiveAt(now))
        {
            return AuthenticateResult.Fail("Invalid, expired, or revoked API key.");
        }

        apiKey.RecordUsage(now);
        await _unitOfWork.SaveChangesAsync(Context.RequestAborted);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, apiKey.CreatedByUserId.ToString()),
            new("workspace_id", apiKey.WorkspaceId.ToString()),
            new("full_name", $"API Key: {apiKey.Name}"),
            new(ClaimTypes.Role, "ApiKey"),
            new("api_key_id", apiKey.Id.ToString()),
            new("api_key_scopes", apiKey.Scopes)
        };

        var identity = new ClaimsIdentity(claims, SchemeName);
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, SchemeName);

        return AuthenticateResult.Success(ticket);
    }
}
