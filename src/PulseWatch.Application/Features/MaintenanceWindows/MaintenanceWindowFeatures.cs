using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.MaintenanceWindows;

public sealed record MaintenanceWindowDto(
    Guid Id,
    MaintenanceScope Scope,
    Guid? ClientId,
    string? ClientName,
    Guid? MonitorId,
    string? MonitorName,
    string Title,
    string? Description,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    bool IsCancelled,
    bool IsCurrentlyActive,
    DateTime CreatedAtUtc);

public sealed record GetMaintenanceWindowsQuery(bool ActiveOnly = false) : IRequest<Result<List<MaintenanceWindowDto>>>;

public sealed class GetMaintenanceWindowsQueryHandler
    : IRequestHandler<GetMaintenanceWindowsQuery, Result<List<MaintenanceWindowDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMaintenanceWindowRepository _windows;

    public GetMaintenanceWindowsQueryHandler(
        ICurrentUserService currentUser,
        IMaintenanceWindowRepository windows)
    {
        _currentUser = currentUser;
        _windows = windows;
    }

    public async Task<Result<List<MaintenanceWindowDto>>> Handle(GetMaintenanceWindowsQuery request, CancellationToken ct)
    {
        var items = await _windows.GetByWorkspaceAsync(_currentUser.WorkspaceId, request.ActiveOnly, ct);
        var now = DateTime.UtcNow;

        var dtos = items.Select(w => new MaintenanceWindowDto(
            w.Id,
            w.Scope,
            w.ClientId,
            w.Client?.Name,
            w.MonitorId,
            w.Monitor?.Name,
            w.Title,
            w.Description,
            w.StartsAtUtc,
            w.EndsAtUtc,
            w.IsCancelled,
            w.IsActiveAt(now),
            w.CreatedAtUtc)).ToList();

        return Result.Success(dtos);
    }
}

public sealed record CreateMaintenanceWindowCommand(
    string Title,
    string? Description,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    Guid? ClientId = null,
    Guid? MonitorId = null) : IRequest<Result<MaintenanceWindowDto>>;

public sealed class CreateMaintenanceWindowCommandValidator : AbstractValidator<CreateMaintenanceWindowCommand>
{
    public CreateMaintenanceWindowCommandValidator()
    {
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(140);
        RuleFor(x => x.Description).MaximumLength(1000);
        RuleFor(x => x.EndsAtUtc)
            .GreaterThan(x => x.StartsAtUtc)
            .WithMessage("EndsAtUtc must be after StartsAtUtc.");
        RuleFor(x => x.EndsAtUtc)
            .GreaterThan(_ => DateTime.UtcNow)
            .WithMessage("Maintenance window end time must be in the future.");
    }
}

public sealed class CreateMaintenanceWindowCommandHandler
    : IRequestHandler<CreateMaintenanceWindowCommand, Result<MaintenanceWindowDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IMonitorRepository _monitors;
    private readonly IMaintenanceWindowRepository _windows;
    private readonly IUnitOfWork _unitOfWork;

    public CreateMaintenanceWindowCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IMonitorRepository monitors,
        IMaintenanceWindowRepository windows,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _monitors = monitors;
        _windows = windows;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MaintenanceWindowDto>> Handle(CreateMaintenanceWindowCommand request, CancellationToken ct)
    {
        var workspaceId = _currentUser.WorkspaceId;
        Guid? resolvedClientId = request.ClientId;
        string? clientName = null;
        string? monitorName = null;

        if (request.MonitorId.HasValue)
        {
            var monitor = await _monitors.GetByIdAsync(workspaceId, request.MonitorId.Value, ct);
            if (monitor is null)
            {
                return Result.Failure<MaintenanceWindowDto>(
                    Error.NotFound("Monitor.NotFound", "Target monitor was not found in your workspace."));
            }

            resolvedClientId = monitor.ClientId;
            clientName = monitor.Client?.Name;
            monitorName = monitor.Name;
        }
        else if (request.ClientId.HasValue)
        {
            var client = await _clients.GetByIdAsync(workspaceId, request.ClientId.Value, ct);
            if (client is null)
            {
                return Result.Failure<MaintenanceWindowDto>(
                    Error.NotFound("Client.NotFound", "Target client was not found in your workspace."));
            }

            clientName = client.Name;
        }

        var window = new MaintenanceWindow(
            workspaceId,
            resolvedClientId,
            request.MonitorId,
            request.Title,
            request.Description,
            request.StartsAtUtc.ToUniversalTime(),
            request.EndsAtUtc.ToUniversalTime(),
            _currentUser.UserId);

        await _windows.AddAsync(window, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new MaintenanceWindowDto(
            window.Id,
            window.Scope,
            window.ClientId,
            clientName,
            window.MonitorId,
            monitorName,
            window.Title,
            window.Description,
            window.StartsAtUtc,
            window.EndsAtUtc,
            window.IsCancelled,
            window.IsActiveAt(DateTime.UtcNow),
            window.CreatedAtUtc));
    }
}

public sealed record CancelMaintenanceWindowCommand(Guid WindowId) : IRequest<Result>;

public sealed class CancelMaintenanceWindowCommandHandler : IRequestHandler<CancelMaintenanceWindowCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMaintenanceWindowRepository _windows;
    private readonly IUnitOfWork _unitOfWork;

    public CancelMaintenanceWindowCommandHandler(
        ICurrentUserService currentUser,
        IMaintenanceWindowRepository windows,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _windows = windows;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(CancelMaintenanceWindowCommand request, CancellationToken ct)
    {
        var window = await _windows.GetByIdAsync(_currentUser.WorkspaceId, request.WindowId, ct);
        if (window is null)
        {
            return Result.Failure(Error.NotFound("MaintenanceWindow.NotFound", "Maintenance window was not found."));
        }

        window.Cancel();
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
