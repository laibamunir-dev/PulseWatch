using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Infrastructure.Persistence;

namespace PulseWatch.Infrastructure.Identity;

public sealed class IdentityService : IIdentityService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly PulseWatchDbContext _dbContext;
    private readonly JwtOptions _jwtOptions;

    public IdentityService(
        UserManager<ApplicationUser> userManager,
        PulseWatchDbContext dbContext,
        IOptions<JwtOptions> jwtOptions)
    {
        _userManager = userManager;
        _dbContext = dbContext;
        _jwtOptions = jwtOptions.Value;
    }

    public async Task<Result<AuthTokenResponse>> RegisterAgencyOwnerAsync(
        string workspaceName,
        string fullName,
        string email,
        string password,
        CancellationToken ct)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var existingUser = await _userManager.FindByEmailAsync(normalizedEmail);
        if (existingUser is not null)
        {
            return Result.Failure<AuthTokenResponse>(
                Error.Conflict("Auth.EmailExists", "An account with this email already exists."));
        }

        var strategy = _dbContext.Database.CreateExecutionStrategy();
        return await strategy.ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(ct);

            var slug = await GenerateUniqueSlugAsync(workspaceName, ct);
            var workspace = new Workspace(workspaceName, slug);
            await _dbContext.Workspaces.AddAsync(workspace, ct);
            await _dbContext.SaveChangesAsync(ct);

            var user = new ApplicationUser
            {
                Id = Guid.NewGuid(),
                UserName = normalizedEmail,
                Email = normalizedEmail,
                FullName = fullName.Trim(),
                WorkspaceId = workspace.Id,
                Role = "Owner",
                EmailConfirmed = true
            };

            var createResult = await _userManager.CreateAsync(user, password);
            if (!createResult.Succeeded)
            {
                await transaction.RollbackAsync(ct);
                var message = string.Join("; ", createResult.Errors.Select(e => e.Description));
                return Result.Failure<AuthTokenResponse>(Error.Validation("Auth.RegistrationFailed", message));
            }

            var tokens = await IssueTokensAsync(user, workspace.Name, ct);
            await transaction.CommitAsync(ct);

            return Result.Success(tokens);
        });
    }

    public async Task<Result<AuthTokenResponse>> LoginAsync(string email, string password, CancellationToken ct)
    {
        var normalizedEmail = email.Trim().ToLowerInvariant();
        var user = await _dbContext.Users
            .Include(u => u.Workspace)
            .FirstOrDefaultAsync(u => u.Email == normalizedEmail, ct);

        if (user is null || !await _userManager.CheckPasswordAsync(user, password))
        {
            return Result.Failure<AuthTokenResponse>(
                Error.Unauthorized("Auth.InvalidCredentials", "Invalid email or password."));
        }

        var tokens = await IssueTokensAsync(user, user.Workspace.Name, ct);
        return Result.Success(tokens);
    }

    public async Task<Result<AuthTokenResponse>> RefreshTokenAsync(string refreshToken, CancellationToken ct)
    {
        var hash = HashToken(refreshToken);
        var storedToken = await _dbContext.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (storedToken is null || !storedToken.IsActive)
        {
            return Result.Failure<AuthTokenResponse>(
                Error.Unauthorized("Auth.InvalidRefreshToken", "Refresh token is invalid or expired."));
        }

        var user = await _dbContext.Users
            .Include(u => u.Workspace)
            .FirstOrDefaultAsync(u => u.Id == storedToken.UserId, ct);

        if (user is null)
        {
            return Result.Failure<AuthTokenResponse>(
                Error.Unauthorized("Auth.UserNotFound", "User account no longer exists."));
        }

        storedToken.Revoke();
        var tokens = await IssueTokensAsync(user, user.Workspace.Name, ct);
        return Result.Success(tokens);
    }

    private async Task<AuthTokenResponse> IssueTokensAsync(ApplicationUser user, string workspaceName, CancellationToken ct)
    {
        var expiresAtUtc = DateTime.UtcNow.AddMinutes(_jwtOptions.AccessTokenExpirationMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("workspace_id", user.WorkspaceId.ToString()),
            new(ClaimTypes.Role, user.Role),
            new("full_name", user.FullName)
        };

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwtOptions.SecretKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAtUtc,
            signingCredentials: credentials);

        var accessToken = new JwtSecurityTokenHandler().WriteToken(jwt);

        var rawRefreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var refreshEntity = new RefreshToken(
            user.Id,
            HashToken(rawRefreshToken),
            DateTime.UtcNow.AddDays(_jwtOptions.RefreshTokenExpirationDays));

        await _dbContext.RefreshTokens.AddAsync(refreshEntity, ct);
        await _dbContext.SaveChangesAsync(ct);

        return new AuthTokenResponse(
            accessToken,
            rawRefreshToken,
            expiresAtUtc,
            user.Id,
            user.WorkspaceId,
            workspaceName,
            user.FullName,
            user.Email ?? string.Empty,
            user.Role);
    }

    private async Task<string> GenerateUniqueSlugAsync(string name, CancellationToken ct)
    {
        var baseSlug = Regex.Replace(name.Trim().ToLowerInvariant(), @"[^a-z0-9]+", "-").Trim('-');
        if (string.IsNullOrWhiteSpace(baseSlug))
        {
            baseSlug = "agency";
        }

        var candidate = baseSlug;
        var suffix = 1;
        while (await _dbContext.Workspaces.AnyAsync(w => w.Slug == candidate, ct))
        {
            candidate = $"{baseSlug}-{suffix++}";
        }

        return candidate;
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
