using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Entities;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.MaintenanceLogs;

public sealed record MaintenanceLogDto(
    Guid Id,
    Guid ClientId,
    string ClientName,
    Guid? MonitorId,
    string? MonitorName,
    Guid? IncidentId,
    string Title,
    MaintenanceCategory Category,
    MaintenanceLogStatus Status,
    string Description,
    string? WorkPerformed,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTime PerformedAtUtc,
    DateTime? CompletedAtUtc,
    int? TimeSpentMinutes,
    bool VisibleToClient,
    DateTime CreatedAtUtc);

public sealed record GetMaintenanceLogsQuery(
    Guid? ClientId = null,
    Guid? MonitorId = null,
    MaintenanceLogStatus? Status = null,
    MaintenanceCategory? Category = null,
    int Take = 50) : IRequest<Result<List<MaintenanceLogDto>>>;

public sealed class GetMaintenanceLogsQueryHandler : IRequestHandler<GetMaintenanceLogsQuery, Result<List<MaintenanceLogDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMaintenanceLogRepository _logs;

    public GetMaintenanceLogsQueryHandler(ICurrentUserService currentUser, IMaintenanceLogRepository logs)
    {
        _currentUser = currentUser;
        _logs = logs;
    }

    public async Task<Result<List<MaintenanceLogDto>>> Handle(GetMaintenanceLogsQuery request, CancellationToken ct)
    {
        var items = await _logs.GetByWorkspaceAsync(
            _currentUser.WorkspaceId,
            request.ClientId,
            request.MonitorId,
            request.Status,
            request.Category,
            Math.Clamp(request.Take, 1, 200),
            ct);

        return Result.Success(items.Select(ToDto).ToList());
    }

    internal static MaintenanceLogDto ToDto(MaintenanceLog l) => new(
        l.Id,
        l.ClientId,
        l.Client?.Name ?? string.Empty,
        l.MonitorId,
        l.Monitor?.Name,
        l.IncidentId,
        l.Title,
        l.Category,
        l.Status,
        l.Description,
        l.WorkPerformed,
        l.AssignedToUserId,
        l.AssignedToName,
        l.PerformedAtUtc,
        l.CompletedAtUtc,
        l.TimeSpentMinutes,
        l.VisibleToClient,
        l.CreatedAtUtc);
}

public sealed record CreateMaintenanceLogCommand(
    Guid ClientId,
    string Title,
    MaintenanceCategory Category,
    string Description,
    Guid? MonitorId = null,
    Guid? IncidentId = null,
    Guid? AssignedToUserId = null,
    MaintenanceLogStatus Status = MaintenanceLogStatus.Planned,
    string? WorkPerformed = null,
    DateTime? PerformedAtUtc = null,
    int? TimeSpentMinutes = null,
    bool VisibleToClient = true) : IRequest<Result<MaintenanceLogDto>>;

public sealed class CreateMaintenanceLogCommandValidator : AbstractValidator<CreateMaintenanceLogCommand>
{
    public CreateMaintenanceLogCommandValidator()
    {
        RuleFor(x => x.ClientId).NotEmpty();
        RuleFor(x => x.Title).NotEmpty().MinimumLength(3).MaximumLength(160);
        RuleFor(x => x.Category).IsInEnum();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Description).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.WorkPerformed).MaximumLength(3000);
        RuleFor(x => x.TimeSpentMinutes).GreaterThanOrEqualTo(0).When(x => x.TimeSpentMinutes.HasValue);
    }
}

public sealed class CreateMaintenanceLogCommandHandler : IRequestHandler<CreateMaintenanceLogCommand, Result<MaintenanceLogDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IClientRepository _clients;
    private readonly IMonitorRepository _monitors;
    private readonly IWorkspaceMemberLookup _members;
    private readonly IMaintenanceLogRepository _logs;
    private readonly IUnitOfWork _unitOfWork;

    public CreateMaintenanceLogCommandHandler(
        ICurrentUserService currentUser,
        IClientRepository clients,
        IMonitorRepository monitors,
        IWorkspaceMemberLookup members,
        IMaintenanceLogRepository logs,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _clients = clients;
        _monitors = monitors;
        _members = members;
        _logs = logs;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MaintenanceLogDto>> Handle(CreateMaintenanceLogCommand request, CancellationToken ct)
    {
        var workspaceId = _currentUser.WorkspaceId;
        var client = await _clients.GetByIdAsync(workspaceId, request.ClientId, ct);
        if (client is null)
        {
            return Result.Failure<MaintenanceLogDto>(Error.NotFound("Client.NotFound", "Target client was not found."));
        }

        string? monitorName = null;
        if (request.MonitorId.HasValue)
        {
            var monitor = await _monitors.GetByIdAsync(workspaceId, request.MonitorId.Value, ct);
            if (monitor is null || monitor.ClientId != client.Id)
            {
                return Result.Failure<MaintenanceLogDto>(
                    Error.NotFound("Monitor.NotFound", "Target monitor does not belong to this client."));
            }
            monitorName = monitor.Name;
        }

        string? assigneeName = null;
        if (request.AssignedToUserId.HasValue)
        {
            var member = await _members.GetMemberByIdAsync(workspaceId, request.AssignedToUserId.Value, ct);
            if (member is null)
            {
                return Result.Failure<MaintenanceLogDto>(
                    Error.NotFound("WorkspaceMember.NotFound", "Assigned developer does not belong to this workspace."));
            }
            assigneeName = member.FullName;
        }

        var log = new MaintenanceLog(
            workspaceId,
            client.Id,
            request.Title,
            request.Category,
            request.Description,
            (request.PerformedAtUtc ?? DateTime.UtcNow).ToUniversalTime(),
            request.MonitorId,
            request.IncidentId,
            request.AssignedToUserId,
            assigneeName,
            request.Status,
            request.WorkPerformed,
            request.TimeSpentMinutes,
            request.VisibleToClient);

        await _logs.AddAsync(log, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new MaintenanceLogDto(
            log.Id,
            log.ClientId,
            client.Name,
            log.MonitorId,
            monitorName,
            log.IncidentId,
            log.Title,
            log.Category,
            log.Status,
            log.Description,
            log.WorkPerformed,
            log.AssignedToUserId,
            log.AssignedToName,
            log.PerformedAtUtc,
            log.CompletedAtUtc,
            log.TimeSpentMinutes,
            log.VisibleToClient,
            log.CreatedAtUtc));
    }
}

public sealed record UpdateMaintenanceLogCommand(
    Guid LogId,
    string Title,
    MaintenanceCategory Category,
    MaintenanceLogStatus Status,
    string Description,
    string? WorkPerformed,
    Guid? AssignedToUserId,
    int? TimeSpentMinutes,
    bool VisibleToClient) : IRequest<Result<MaintenanceLogDto>>;

public sealed class UpdateMaintenanceLogCommandHandler : IRequestHandler<UpdateMaintenanceLogCommand, Result<MaintenanceLogDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMaintenanceLogRepository _logs;
    private readonly IWorkspaceMemberLookup _members;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateMaintenanceLogCommandHandler(
        ICurrentUserService currentUser,
        IMaintenanceLogRepository logs,
        IWorkspaceMemberLookup members,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _logs = logs;
        _members = members;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MaintenanceLogDto>> Handle(UpdateMaintenanceLogCommand request, CancellationToken ct)
    {
        var log = await _logs.GetByIdAsync(_currentUser.WorkspaceId, request.LogId, ct);
        if (log is null)
        {
            return Result.Failure<MaintenanceLogDto>(Error.NotFound("MaintenanceLog.NotFound", "Maintenance log was not found."));
        }

        string? assigneeName = null;
        if (request.AssignedToUserId.HasValue)
        {
            var member = await _members.GetMemberByIdAsync(_currentUser.WorkspaceId, request.AssignedToUserId.Value, ct);
            if (member is null)
            {
                return Result.Failure<MaintenanceLogDto>(
                    Error.NotFound("WorkspaceMember.NotFound", "Assigned developer does not belong to this workspace."));
            }
            assigneeName = member.FullName;
        }

        log.Update(
            request.Title,
            request.Category,
            request.Status,
            request.Description,
            request.WorkPerformed,
            request.AssignedToUserId,
            assigneeName,
            request.TimeSpentMinutes,
            request.VisibleToClient);

        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success(GetMaintenanceLogsQueryHandler.ToDto(log));
    }
}

public sealed record CompleteMaintenanceLogCommand(
    Guid LogId,
    string WorkPerformed,
    int? TimeSpentMinutes = null) : IRequest<Result<MaintenanceLogDto>>;

public sealed class CompleteMaintenanceLogCommandValidator : AbstractValidator<CompleteMaintenanceLogCommand>
{
    public CompleteMaintenanceLogCommandValidator()
    {
        RuleFor(x => x.LogId).NotEmpty();
        RuleFor(x => x.WorkPerformed).NotEmpty().MinimumLength(3).MaximumLength(3000);
        RuleFor(x => x.TimeSpentMinutes).GreaterThanOrEqualTo(0).When(x => x.TimeSpentMinutes.HasValue);
    }
}

public sealed class CompleteMaintenanceLogCommandHandler : IRequestHandler<CompleteMaintenanceLogCommand, Result<MaintenanceLogDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMaintenanceLogRepository _logs;
    private readonly IUnitOfWork _unitOfWork;

    public CompleteMaintenanceLogCommandHandler(
        ICurrentUserService currentUser,
        IMaintenanceLogRepository logs,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _logs = logs;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<MaintenanceLogDto>> Handle(CompleteMaintenanceLogCommand request, CancellationToken ct)
    {
        var log = await _logs.GetByIdAsync(_currentUser.WorkspaceId, request.LogId, ct);
        if (log is null)
        {
            return Result.Failure<MaintenanceLogDto>(Error.NotFound("MaintenanceLog.NotFound", "Maintenance log was not found."));
        }

        log.Complete(request.WorkPerformed, request.TimeSpentMinutes, DateTime.UtcNow);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success(GetMaintenanceLogsQueryHandler.ToDto(log));
    }
}

public sealed record DeleteMaintenanceLogCommand(Guid LogId) : IRequest<Result>;

public sealed class DeleteMaintenanceLogCommandHandler : IRequestHandler<DeleteMaintenanceLogCommand, Result>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IMaintenanceLogRepository _logs;
    private readonly IUnitOfWork _unitOfWork;

    public DeleteMaintenanceLogCommandHandler(
        ICurrentUserService currentUser,
        IMaintenanceLogRepository logs,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _logs = logs;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> Handle(DeleteMaintenanceLogCommand request, CancellationToken ct)
    {
        var log = await _logs.GetByIdAsync(_currentUser.WorkspaceId, request.LogId, ct);
        if (log is null)
        {
            return Result.Failure(Error.NotFound("MaintenanceLog.NotFound", "Maintenance log was not found."));
        }

        _logs.Remove(log);
        await _unitOfWork.SaveChangesAsync(ct);
        return Result.Success();
    }
}
