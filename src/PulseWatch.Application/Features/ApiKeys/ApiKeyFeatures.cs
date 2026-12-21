using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Application.Features.ApiKeys;

public sealed record ApiKeyDto(
    Guid Id,
    string Name,
    string KeyPrefix,
    string Scopes,
    DateTime? ExpiresAtUtc,
    DateTime? LastUsedAtUtc,
    bool IsRevoked,
    DateTime CreatedAtUtc);

public sealed record CreatedApiKeyDto(
    ApiKeyDto Key,
    string PlaintextKey);

public sealed record GetApiKeysQuery : IRequest<Result<List<ApiKeyDto>>>;

public sealed class GetApiKeysQueryHandler : IRequestHandler<GetApiKeysQuery, Result<List<ApiKeyDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IApiKeyRepository _apiKeys;

    public GetApiKeysQueryHandler(ICurrentUserService currentUser, IApiKeyRepository apiKeys)
    {
        _currentUser = currentUser;
        _apiKeys = apiKeys;
    }

    public async Task<Result<List<ApiKeyDto>>> Handle(GetApiKeysQuery request, CancellationToken ct)
    {
        var keys = await _apiKeys.GetByWorkspaceAsync(_currentUser.WorkspaceId, ct);
        return Result.Success(keys.Select(ToDto).ToList());
    }

    internal static ApiKeyDto ToDto(ApiKey k) => new(
        k.Id,
        k.Name,
        k.KeyPrefix,
        k.Scopes,
        k.ExpiresAtUtc,
        k.LastUsedAtUtc,
        k.IsRevoked,
        k.CreatedAtUtc);
}

public sealed record CreateApiKeyCommand(
    string Name,
    string Scopes = "read,write,deployments",
    int? ExpiresInDays = null) : IRequest<Result<CreatedApiKeyDto>>;

public sealed class CreateApiKeyCommandValidator : AbstractValidator<CreateApiKeyCommand>
{
    public CreateApiKeyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Scopes).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ExpiresInDays).InclusiveBetween(1, 365).When(x => x.ExpiresInDays.HasValue);
    }
}

public sealed class CreateApiKeyCommandHandler : IRequestHandler<CreateApiKeyCommand, Result<CreatedApiKeyDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IApiKeyRepository _apiKeys;
    private readonly IUnitOfWork _unitOfWork;

    public CreateApiKeyCommandHandler(
        ICurrentUserService currentUser,
        IWorkspaceRepository workspaces,
        IApiKeyRepository apiKeys,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
        _apiKeys = apiKeys;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<CreatedApiKeyDto>> Handle(CreateApiKeyCommand request, CancellationToken ct)
    {
        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is not null)
        {
            var limits = PlanCatalog.GetLimits(workspace.Plan);
            var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
            if (usage.ActiveApiKeys >= limits.MaxApiKeys)
            {
                return Result.Failure<CreatedApiKeyDto>(Error.Forbidden(
                    "Quota.ApiKeysExceeded",
                    $"Your {limits.DisplayName} plan allows up to {limits.MaxApiKeys} active API keys."));
            }
        }

        DateTime? expiresAt = request.ExpiresInDays.HasValue
            ? DateTime.UtcNow.AddDays(request.ExpiresInDays.Value)
            : null;

        var (entity, plaintext) = ApiKey.Create(
            _currentUser.WorkspaceId,
            _currentUser.UserId,
            request.Name,
            request.Scopes,
            expiresAt);

        await _apiKeys.AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new CreatedApiKeyDto(GetApiKeysQueryHandler.ToDto(entity), plaintext));
    }
}

public sealed record RevokeApiKeyCommand(Guid ApiKeyId) : IRequest<Result>;

public sealed class RevokeApiKeyCommandHandler : IRequestHandler<RevokeApiKeyCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IApiKeyRepository _apiKeys;
    private readonly IUnitOfWork _unitOfWork;

    public RevokeApiKeyCommandHandler(
        ICurrentUserService currentUser,
        IApiKeyRepository apiKeys,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _apiKeys = apiKeys;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(RevokeApiKeyCommand request, CancellationToken ct)
    {
        var key = await _apiKeys.GetByIdAsync(_currentUser.WorkspaceId, request.ApiKeyId, ct);
        if (key is null)
        {
            return Result.Failure(Error.NotFound("ApiKey.NotFound", "API key was not found."));
        }

        key.Revoke();
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
