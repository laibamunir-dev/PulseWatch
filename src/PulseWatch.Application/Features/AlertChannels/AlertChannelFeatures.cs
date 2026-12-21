using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Application.Features.AlertChannels;

public sealed record AlertChannelDto(
    Guid Id,
    Guid? ClientId,
    string? ClientName,
    string Name,
    AlertChannelType ChannelType,
    string Target,
    bool HasSigningSecret,
    bool NotifyOnDown,
    bool NotifyOnRecovery,
    bool NotifyOnSslExpiry,
    bool IsEnabled,
    DateTime CreatedAtUtc);

public sealed record AlertDeliveryLogDto(
    Guid Id,
    Guid AlertChannelId,
    string ChannelName,
    AlertChannelType ChannelType,
    Guid? MonitorId,
    Guid? IncidentId,
    AlertEventType EventType,
    bool IsSuccess,
    int AttemptCount,
    int? HttpStatusCode,
    string? ErrorMessage,
    DateTime SentAtUtc);

public sealed record GetAlertChannelsQuery : IRequest<Result<List<AlertChannelDto>>>;

public sealed class GetAlertChannelsQueryHandler : IRequestHandler<GetAlertChannelsQuery, Result<List<AlertChannelDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAlertChannelRepository _channels;

    public GetAlertChannelsQueryHandler(ICurrentUserService currentUser, IAlertChannelRepository channels)
    {
        _currentUser = currentUser;
        _channels = channels;
    }

    public async Task<Result<List<AlertChannelDto>>> Handle(GetAlertChannelsQuery request, CancellationToken ct)
    {
        var items = await _channels.GetByWorkspaceAsync(_currentUser.WorkspaceId, ct);
        return Result.Success(items.Select(ToDto).ToList());
    }

    internal static AlertChannelDto ToDto(AlertChannel c) => new(
        c.Id,
        c.ClientId,
        c.Client?.Name,
        c.Name,
        c.ChannelType,
        c.Target,
        !string.IsNullOrWhiteSpace(c.SigningSecret),
        c.NotifyOnDown,
        c.NotifyOnRecovery,
        c.NotifyOnSslExpiry,
        c.IsEnabled,
        c.CreatedAtUtc);
}

public sealed record CreateAlertChannelCommand(
    string Name,
    AlertChannelType ChannelType,
    string Target,
    Guid? ClientId = null,
    string? SigningSecret = null,
    bool NotifyOnDown = true,
    bool NotifyOnRecovery = true,
    bool NotifyOnSslExpiry = true) : IRequest<Result<AlertChannelDto>>;

public sealed class CreateAlertChannelCommandValidator : AbstractValidator<CreateAlertChannelCommand>
{
    public CreateAlertChannelCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.ChannelType).IsInEnum();
        RuleFor(x => x.Target).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Target)
            .EmailAddress()
            .When(x => x.ChannelType == AlertChannelType.Email)
            .WithMessage("Target must be a valid email address for Email alert channels.");
        RuleFor(x => x.Target)
            .Must(url => Uri.TryCreate(url, UriKind.Absolute, out var uri)
                         && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            .When(x => x.ChannelType != AlertChannelType.Email)
            .WithMessage("Target must be a valid absolute HTTP/HTTPS webhook URL.");
        RuleFor(x => x.SigningSecret).MaximumLength(256);
    }
}

public sealed class CreateAlertChannelCommandHandler : IRequestHandler<CreateAlertChannelCommand, Result<AlertChannelDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IClientRepository _clients;
    private readonly IAlertChannelRepository _channels;
    private readonly ISsrfUrlValidator _ssrfValidator;
    private readonly IUnitOfWork _unitOfWork;

    public CreateAlertChannelCommandHandler(
        ICurrentUserService currentUser,
        IWorkspaceRepository workspaces,
        IClientRepository clients,
        IAlertChannelRepository channels,
        ISsrfUrlValidator ssrfValidator,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
        _clients = clients;
        _channels = channels;
        _ssrfValidator = ssrfValidator;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AlertChannelDto>> Handle(CreateAlertChannelCommand request, CancellationToken ct)
    {
        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is not null)
        {
            var limits = PlanCatalog.GetLimits(workspace.Plan);
            var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
            if (usage.AlertChannels >= limits.MaxAlertChannels)
            {
                return Result.Failure<AlertChannelDto>(Error.Forbidden(
                    "Quota.AlertChannelsExceeded",
                    $"Your {limits.DisplayName} plan allows up to {limits.MaxAlertChannels} alert channels."));
            }
        }

        if (request.ClientId.HasValue)
        {
            var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId.Value, ct);
            if (client is null)
            {
                return Result.Failure<AlertChannelDto>(
                    Error.NotFound("Client.NotFound", "Target client was not found in your workspace."));
            }
        }

        if (request.ChannelType != AlertChannelType.Email)
        {
            var (isAllowed, reason) = await _ssrfValidator.ValidateUrlAsync(request.Target, ct);
            if (!isAllowed)
            {
                return Result.Failure<AlertChannelDto>(
                    Error.Validation("AlertChannel.SsrfBlocked", reason ?? "Webhook URL is not permitted."));
            }
        }

        var channel = new AlertChannel(
            _currentUser.WorkspaceId,
            request.ClientId,
            request.Name,
            request.ChannelType,
            request.Target,
            request.SigningSecret,
            request.NotifyOnDown,
            request.NotifyOnRecovery,
            request.NotifyOnSslExpiry);

        await _channels.AddAsync(channel, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(GetAlertChannelsQueryHandler.ToDto(channel));
    }
}

public sealed record UpdateAlertChannelCommand(
    Guid ChannelId,
    string Name,
    string Target,
    string? SigningSecret,
    bool NotifyOnDown,
    bool NotifyOnRecovery,
    bool NotifyOnSslExpiry,
    bool IsEnabled) : IRequest<Result<AlertChannelDto>>;

public sealed class UpdateAlertChannelCommandValidator : AbstractValidator<UpdateAlertChannelCommand>
{
    public UpdateAlertChannelCommandValidator()
    {
        RuleFor(x => x.ChannelId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.Target).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.SigningSecret).MaximumLength(256);
    }
}

public sealed class UpdateAlertChannelCommandHandler : IRequestHandler<UpdateAlertChannelCommand, Result<AlertChannelDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAlertChannelRepository _channels;
    private readonly ISsrfUrlValidator _ssrfValidator;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateAlertChannelCommandHandler(
        ICurrentUserService currentUser,
        IAlertChannelRepository channels,
        ISsrfUrlValidator ssrfValidator,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _channels = channels;
        _ssrfValidator = ssrfValidator;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AlertChannelDto>> Handle(UpdateAlertChannelCommand request, CancellationToken ct)
    {
        var channel = await _channels.GetByIdAsync(_currentUser.WorkspaceId, request.ChannelId, ct);
        if (channel is null)
        {
            return Result.Failure<AlertChannelDto>(Error.NotFound("AlertChannel.NotFound", "Alert channel was not found."));
        }

        if (channel.ChannelType != AlertChannelType.Email)
        {
            var (isAllowed, reason) = await _ssrfValidator.ValidateUrlAsync(request.Target, ct);
            if (!isAllowed)
            {
                return Result.Failure<AlertChannelDto>(
                    Error.Validation("AlertChannel.SsrfBlocked", reason ?? "Webhook URL is not permitted."));
            }
        }

        channel.Update(
            request.Name,
            request.Target,
            request.SigningSecret,
            request.NotifyOnDown,
            request.NotifyOnRecovery,
            request.NotifyOnSslExpiry,
            request.IsEnabled);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success(GetAlertChannelsQueryHandler.ToDto(channel));
    }
}

public sealed record DeleteAlertChannelCommand(Guid ChannelId) : IRequest<Result>;

public sealed class DeleteAlertChannelCommandHandler : IRequestHandler<DeleteAlertChannelCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAlertChannelRepository _channels;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteAlertChannelCommandHandler(
        ICurrentUserService currentUser,
        IAlertChannelRepository channels,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _channels = channels;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteAlertChannelCommand request, CancellationToken ct)
    {
        var channel = await _channels.GetByIdAsync(_currentUser.WorkspaceId, request.ChannelId, ct);
        if (channel is null)
        {
            return Result.Failure(Error.NotFound("AlertChannel.NotFound", "Alert channel was not found."));
        }

        _channels.Remove(channel);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed record SendTestAlertCommand(Guid ChannelId) : IRequest<Result<AlertDeliveryResult>>;

public sealed class SendTestAlertCommandHandler : IRequestHandler<SendTestAlertCommand, Result<AlertDeliveryResult>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAlertChannelRepository _channels;
    private readonly IAlertNotificationDispatcher _dispatcher;
    private readonly IUnitOfWork _unitOfWork;

    public SendTestAlertCommandHandler(
        ICurrentUserService currentUser,
        IAlertChannelRepository channels,
        IAlertNotificationDispatcher dispatcher,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _channels = channels;
        _dispatcher = dispatcher;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<AlertDeliveryResult>> Handle(SendTestAlertCommand request, CancellationToken ct)
    {
        var channel = await _channels.GetByIdAsync(_currentUser.WorkspaceId, request.ChannelId, ct);
        if (channel is null)
        {
            return Result.Failure<AlertDeliveryResult>(
                Error.NotFound("AlertChannel.NotFound", "Alert channel was not found."));
        }

        var now = DateTime.UtcNow;
        var payload = new AlertDispatchPayload(
            _currentUser.WorkspaceId,
            channel.ClientId ?? Guid.Empty,
            MonitorId: null,
            IncidentId: null,
            AlertEventType.TestAlert,
            Title: "PulseWatch Test Alert",
            MonitorName: "Test Monitor",
            MonitorUrl: "https://pulsewatch.dev",
            Summary: $"Verification alert triggered by {_currentUser.FullName}.",
            SuggestedAction: "No action needed — your alert channel is configured properly.",
            OccurredAtUtc: now);

        var result = await _dispatcher.SendToChannelAsync(channel, payload, ct);

        await _channels.AddDeliveryLogAsync(new AlertDeliveryLog(
            _currentUser.WorkspaceId,
            channel.Id,
            monitorId: null,
            incidentId: null,
            AlertEventType.TestAlert,
            result.IsSuccess,
            result.AttemptCount,
            result.HttpStatusCode,
            result.ErrorMessage,
            now), ct);

        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(result);
    }
}

public sealed record GetAlertDeliveryLogsQuery(int Take = 50) : IRequest<Result<List<AlertDeliveryLogDto>>>;

public sealed class GetAlertDeliveryLogsQueryHandler : IRequestHandler<GetAlertDeliveryLogsQuery, Result<List<AlertDeliveryLogDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IAlertChannelRepository _channels;

    public GetAlertDeliveryLogsQueryHandler(ICurrentUserService currentUser, IAlertChannelRepository channels)
    {
        _currentUser = currentUser;
        _channels = channels;
    }

    public async Task<Result<List<AlertDeliveryLogDto>>> Handle(GetAlertDeliveryLogsQuery request, CancellationToken ct)
    {
        var logs = await _channels.GetRecentDeliveryLogsAsync(_currentUser.WorkspaceId, Math.Clamp(request.Take, 1, 200), ct);

        var dtos = logs.Select(l => new AlertDeliveryLogDto(
            l.Id,
            l.AlertChannelId,
            l.AlertChannel?.Name ?? string.Empty,
            l.AlertChannel?.ChannelType ?? AlertChannelType.Webhook,
            l.MonitorId,
            l.IncidentId,
            l.EventType,
            l.IsSuccess,
            l.AttemptCount,
            l.HttpStatusCode,
            l.ErrorMessage,
            l.SentAtUtc)).ToList();

        return Result.Success(dtos);
    }
}
