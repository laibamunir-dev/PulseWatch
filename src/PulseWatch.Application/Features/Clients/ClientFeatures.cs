using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Application.Features.Clients;

public sealed record ClientSummaryDto(
    Guid Id,
    string Name,
    string ContactEmail,
    string? CompanyUrl,
    string? Notes,
    bool IsActive,
    int TotalMonitors,
    int UpMonitors,
    int DownMonitors,
    DateTime CreatedAtUtc);

public sealed record ClientDetailDto(
    Guid Id,
    string Name,
    string ContactEmail,
    string? CompanyUrl,
    string? Notes,
    bool IsActive,
    DateTime CreatedAtUtc,
    List<ClientMonitorItemDto> Monitors);

public sealed record ClientMonitorItemDto(
    Guid Id,
    string Name,
    string Url,
    MonitorType MonitorType,
    MonitorStatus CurrentStatus,
    bool IsPaused,
    DateTime? LastCheckedAtUtc,
    DateTime? SslExpiresAtUtc);

public sealed record CreateClientCommand(
    string Name,
    string ContactEmail,
    string? CompanyUrl,
    string? Notes) : IRequest<Result<ClientSummaryDto>>;

public sealed class CreateClientCommandValidator : AbstractValidator<CreateClientCommand>
{
    public CreateClientCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.CompanyUrl)
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage("CompanyUrl must be a valid absolute URL.")
            .MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class CreateClientCommandHandler : IRequestHandler<CreateClientCommand, Result<ClientSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IClientRepository _clients;
    private readonly IUnitOfWork _unitOfWork;

    public CreateClientCommandHandler(
        ICurrentUserService currentUser,
        IWorkspaceRepository workspaces,
        IClientRepository clients,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
        _clients = clients;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ClientSummaryDto>> Handle(CreateClientCommand request, CancellationToken ct)
    {
        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is not null)
        {
            var limits = PlanCatalog.GetLimits(workspace.Plan);
            var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
            if (usage.ActiveClients >= limits.MaxClients)
            {
                return Result.Failure<ClientSummaryDto>(Error.Forbidden(
                    "Quota.ClientsExceeded",
                    $"Your {limits.DisplayName} plan allows up to {limits.MaxClients} active clients. Upgrade to add more."));
            }
        }

        var client = new Client(
            _currentUser.WorkspaceId,
            request.Name,
            request.ContactEmail,
            request.CompanyUrl,
            request.Notes);

        await _clients.AddAsync(client, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new ClientSummaryDto(
            client.Id,
            client.Name,
            client.ContactEmail,
            client.CompanyUrl,
            client.Notes,
            client.IsActive,
            0,
            0,
            0,
            client.CreatedAtUtc));
    }
}

public sealed record GetClientsQuery(bool IncludeInactive = false) : IRequest<Result<List<ClientSummaryDto>>>;

public sealed class GetClientsQueryHandler : IRequestHandler<GetClientsQuery, Result<List<ClientSummaryDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;

    public GetClientsQueryHandler(ICurrentUserService currentUser, IClientRepository clients)
    {
        _currentUser = currentUser;
        _clients = clients;
    }

    public async Task<Result<List<ClientSummaryDto>>> Handle(GetClientsQuery request, CancellationToken ct)
    {
        var clients = await _clients.GetByWorkspaceAsync(_currentUser.WorkspaceId, request.IncludeInactive, ct);

        var dtos = clients.Select(c => new ClientSummaryDto(
            c.Id,
            c.Name,
            c.ContactEmail,
            c.CompanyUrl,
            c.Notes,
            c.IsActive,
            c.Monitors.Count,
            c.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Up),
            c.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Down),
            c.CreatedAtUtc)).ToList();

        return Result.Success(dtos);
    }
}

public sealed record GetClientByIdQuery(Guid ClientId) : IRequest<Result<ClientDetailDto>>;

public sealed class GetClientByIdQueryHandler : IRequestHandler<GetClientByIdQuery, Result<ClientDetailDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;

    public GetClientByIdQueryHandler(ICurrentUserService currentUser, IClientRepository clients)
    {
        _currentUser = currentUser;
        _clients = clients;
    }

    public async Task<Result<ClientDetailDto>> Handle(GetClientByIdQuery request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure<ClientDetailDto>(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        return Result.Success(new ClientDetailDto(
            client.Id,
            client.Name,
            client.ContactEmail,
            client.CompanyUrl,
            client.Notes,
            client.IsActive,
            client.CreatedAtUtc,
            client.Monitors.Select(m => new ClientMonitorItemDto(
                m.Id,
                m.Name,
                m.Url,
                m.MonitorType,
                m.CurrentStatus,
                m.IsPaused,
                m.LastCheckedAtUtc,
                m.SslExpiresAtUtc)).ToList()));
    }
}

public sealed record UpdateClientCommand(
    Guid ClientId,
    string Name,
    string ContactEmail,
    string? CompanyUrl,
    string? Notes) : IRequest<Result<ClientSummaryDto>>;

public sealed class UpdateClientCommandValidator : AbstractValidator<UpdateClientCommand>
{
    public UpdateClientCommandValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.Name).NotEmpty().MinimumLength(2).MaximumLength(120);
        RuleFor(x => x.ContactEmail).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.CompanyUrl)
            .Must(url => string.IsNullOrWhiteSpace(url) || Uri.TryCreate(url, UriKind.Absolute, out _))
            .WithMessage("CompanyUrl must be a valid absolute URL.")
            .MaximumLength(500);
        RuleFor(x => x.Notes).MaximumLength(1000);
    }
}

public sealed class UpdateClientCommandHandler : IRequestHandler<UpdateClientCommand, Result<ClientSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateClientCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<ClientSummaryDto>> Handle(UpdateClientCommand request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure<ClientSummaryDto>(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        client.Update(request.Name, request.ContactEmail, request.CompanyUrl, request.Notes);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new ClientSummaryDto(
            client.Id,
            client.Name,
            client.ContactEmail,
            client.CompanyUrl,
            client.Notes,
            client.IsActive,
            client.Monitors.Count,
            client.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Up),
            client.Monitors.Count(m => m.CurrentStatus == MonitorStatus.Down),
            client.CreatedAtUtc));
    }
}

public sealed record DeleteClientCommand(Guid ClientId) : IRequest<Result>;

public sealed class DeleteClientCommandHandler : IRequestHandler<DeleteClientCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteClientCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteClientCommand request, CancellationToken ct)
    {
        var client = await _clients.GetByIdAsync(_currentUser.WorkspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure(Error.NotFound("Client.NotFound", "Client was not found."));
        }

        client.Deactivate();
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
