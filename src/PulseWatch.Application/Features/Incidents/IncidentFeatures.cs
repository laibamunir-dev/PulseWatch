using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Enums;

namespace PulseWatch.Application.Features.Incidents;

public sealed record IncidentSummaryDto(
    Guid Id,
    Guid MonitorId,
    string MonitorName,
    Guid ClientId,
    string ClientName,
    IncidentStatus Status,
    FailureType FailureType,
    int? HttpStatusCode,
    int? ResponseTimeMs,
    string DiagnosticSummary,
    string SuggestedAction,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTime StartedAtUtc,
    DateTime? ResolvedAtUtc,
    int DurationSeconds);

public sealed record IncidentTimelineEventDto(
    Guid Id,
    IncidentEventType EventType,
    string Message,
    Guid? ActorUserId,
    string ActorName,
    DateTime OccurredAtUtc);

public sealed record IncidentDetailDto(
    IncidentSummaryDto Incident,
    DateTime? PreviousSuccessfulCheckAtUtc,
    int RecentIncidentsCount30d,
    string? ResolutionNote,
    Guid? CorrelatedDeploymentId,
    string? DeploymentCorrelationSummary,
    List<IncidentTimelineEventDto> Timeline);

public sealed record GetIncidentsQuery(
    IncidentStatus? Status = null,
    Guid? MonitorId = null,
    Guid? ClientId = null,
    int Take = 50) : IRequest<Result<List<IncidentSummaryDto>>>;

public sealed class GetIncidentsQueryHandler : IRequestHandler<GetIncidentsQuery, Result<List<IncidentSummaryDto>>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IIncidentRepository _incidents;

    public GetIncidentsQueryHandler(ICurrentUserService currentUser, IIncidentRepository incidents)
    {
        _currentUser = currentUser;
        _incidents = incidents;
    }

    public async Task<Result<List<IncidentSummaryDto>>> Handle(GetIncidentsQuery request, CancellationToken ct)
    {
        var take = Math.Clamp(request.Take, 1, 200);
        var items = await _incidents.GetByWorkspaceAsync(
            _currentUser.WorkspaceId,
            request.Status,
            request.MonitorId,
            request.ClientId,
            take,
            ct);

        var now = DateTime.UtcNow;
        var dtos = items.Select(i => ToSummaryDto(i, now)).ToList();
        return Result.Success(dtos);
    }

    internal static IncidentSummaryDto ToSummaryDto(Domain.Entities.Incident i, DateTime utcNow) => new(
        i.Id,
        i.MonitorId,
        i.Monitor?.Name ?? string.Empty,
        i.Monitor?.ClientId ?? Guid.Empty,
        i.Monitor?.Client?.Name ?? string.Empty,
        i.Status,
        i.FailureType,
        i.HttpStatusCode,
        i.ResponseTimeMs,
        i.DiagnosticSummary,
        i.SuggestedAction,
        i.AssignedToUserId,
        i.AssignedToName,
        i.StartedAtUtc,
        i.ResolvedAtUtc,
        i.GetDurationSeconds(utcNow));
}

public sealed record GetIncidentByIdQuery(Guid IncidentId) : IRequest<Result<IncidentDetailDto>>;

public sealed class GetIncidentByIdQueryHandler : IRequestHandler<GetIncidentByIdQuery, Result<IncidentDetailDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IIncidentRepository _incidents;

    public GetIncidentByIdQueryHandler(ICurrentUserService currentUser, IIncidentRepository incidents)
    {
        _currentUser = currentUser;
        _incidents = incidents;
    }

    public async Task<Result<IncidentDetailDto>> Handle(GetIncidentByIdQuery request, CancellationToken ct)
    {
        var incident = await _incidents.GetByIdWithTimelineAsync(_currentUser.WorkspaceId, request.IncidentId, ct);
        if (incident is null)
        {
            return Result.Failure<IncidentDetailDto>(Error.NotFound("Incident.NotFound", "Incident was not found."));
        }

        var now = DateTime.UtcNow;
        var recentCount = await _incidents.CountRecentForMonitorAsync(incident.MonitorId, now.AddDays(-30), ct);

        var timeline = incident.TimelineEvents
            .OrderBy(e => e.OccurredAtUtc)
            .Select(e => new IncidentTimelineEventDto(
                e.Id,
                e.EventType,
                e.Message,
                e.ActorUserId,
                e.ActorName,
                e.OccurredAtUtc))
            .ToList();

        return Result.Success(new IncidentDetailDto(
            GetIncidentsQueryHandler.ToSummaryDto(incident, now),
            incident.PreviousSuccessfulCheckAtUtc,
            recentCount,
            incident.ResolutionNote,
            incident.CorrelatedDeploymentId,
            incident.DeploymentCorrelationSummary,
            timeline));
    }
}

public sealed record AssignIncidentCommand(Guid IncidentId, Guid? AssigneeUserId) : IRequest<Result<IncidentSummaryDto>>;

public sealed class AssignIncidentCommandHandler : IRequestHandler<AssignIncidentCommand, Result<IncidentSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IIncidentRepository _incidents;
    private readonly IWorkspaceMemberLookup _memberLookup;
    private readonly IUnitOfWork _unitOfWork;

    public AssignIncidentCommandHandler(
        ICurrentUserService currentUser,
        IIncidentRepository incidents,
        IWorkspaceMemberLookup memberLookup,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _incidents = incidents;
        _memberLookup = memberLookup;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<IncidentSummaryDto>> Handle(AssignIncidentCommand request, CancellationToken ct)
    {
        var incident = await _incidents.GetByIdWithTimelineAsync(_currentUser.WorkspaceId, request.IncidentId, ct);
        if (incident is null)
        {
            return Result.Failure<IncidentSummaryDto>(Error.NotFound("Incident.NotFound", "Incident was not found."));
        }

        string? assigneeName = null;
        if (request.AssigneeUserId.HasValue)
        {
            var member = await _memberLookup.GetMemberByIdAsync(_currentUser.WorkspaceId, request.AssigneeUserId.Value, ct);
            if (member is null)
            {
                return Result.Failure<IncidentSummaryDto>(
                    Error.NotFound("WorkspaceMember.NotFound", "Target team member does not belong to this workspace."));
            }

            assigneeName = member.FullName;
        }

        var now = DateTime.UtcNow;
        var timelineEvent = incident.AssignTo(
            request.AssigneeUserId,
            assigneeName,
            _currentUser.UserId,
            _currentUser.FullName,
            now);

        await _incidents.AddTimelineEventAsync(timelineEvent, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(GetIncidentsQueryHandler.ToSummaryDto(incident, now));
    }
}

public sealed record UpdateIncidentStatusCommand(
    Guid IncidentId,
    IncidentStatus Status,
    string? Note = null) : IRequest<Result<IncidentSummaryDto>>;

public sealed class UpdateIncidentStatusCommandValidator : AbstractValidator<UpdateIncidentStatusCommand>
{
    public UpdateIncidentStatusCommandValidator()
    {
        RuleFor(x => x.IncidentId).NotEmpty();
        RuleFor(x => x.Status).IsInEnum();
        RuleFor(x => x.Note).MaximumLength(1000);
    }
}

public sealed class UpdateIncidentStatusCommandHandler : IRequestHandler<UpdateIncidentStatusCommand, Result<IncidentSummaryDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IIncidentRepository _incidents;
    private readonly IMonitorRealtimeNotifier _realtimeNotifier;
    private readonly IUnitOfWork _unitOfWork;

    public UpdateIncidentStatusCommandHandler(
        ICurrentUserService currentUser,
        IIncidentRepository incidents,
        IMonitorRealtimeNotifier realtimeNotifier,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _incidents = incidents;
        _realtimeNotifier = realtimeNotifier;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<IncidentSummaryDto>> Handle(UpdateIncidentStatusCommand request, CancellationToken ct)
    {
        var incident = await _incidents.GetByIdWithTimelineAsync(_currentUser.WorkspaceId, request.IncidentId, ct);
        if (incident is null)
        {
            return Result.Failure<IncidentSummaryDto>(Error.NotFound("Incident.NotFound", "Incident was not found."));
        }

        if (incident.Status == IncidentStatus.Resolved)
        {
            return Result.Failure<IncidentSummaryDto>(
                Error.Conflict("Incident.AlreadyResolved", "Resolved incidents cannot change status."));
        }

        var now = DateTime.UtcNow;
        var (changed, timelineEvent) = incident.UpdateStatus(
            request.Status,
            request.Note,
            _currentUser.UserId,
            _currentUser.FullName,
            now);

        if (changed && timelineEvent is not null)
        {
            await _incidents.AddTimelineEventAsync(timelineEvent, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await _realtimeNotifier.NotifyIncidentChangedAsync(new IncidentBroadcast(
                incident.WorkspaceId,
                incident.MonitorId,
                incident.Id,
                incident.Monitor?.Name ?? string.Empty,
                incident.Status,
                incident.FailureType,
                incident.DiagnosticSummary,
                incident.SuggestedAction,
                now), ct);
        }

        return Result.Success(GetIncidentsQueryHandler.ToSummaryDto(incident, now));
    }
}

public sealed record AddIncidentNoteCommand(Guid IncidentId, string Note) : IRequest<Result<IncidentTimelineEventDto>>;

public sealed class AddIncidentNoteCommandValidator : AbstractValidator<AddIncidentNoteCommand>
{
    public AddIncidentNoteCommandValidator()
    {
        RuleFor(x => x.IncidentId).NotEmpty();
        RuleFor(x => x.Note).NotEmpty().MinimumLength(2).MaximumLength(1500);
    }
}

public sealed class AddIncidentNoteCommandHandler : IRequestHandler<AddIncidentNoteCommand, Result<IncidentTimelineEventDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IIncidentRepository _incidents;
    private readonly IUnitOfWork _unitOfWork;

    public AddIncidentNoteCommandHandler(
        ICurrentUserService currentUser,
        IIncidentRepository incidents,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _incidents = incidents;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<IncidentTimelineEventDto>> Handle(AddIncidentNoteCommand request, CancellationToken ct)
    {
        var incident = await _incidents.GetByIdWithTimelineAsync(_currentUser.WorkspaceId, request.IncidentId, ct);
        if (incident is null)
        {
            return Result.Failure<IncidentTimelineEventDto>(Error.NotFound("Incident.NotFound", "Incident was not found."));
        }

        var timelineEvent = incident.AddNote(request.Note, _currentUser.UserId, _currentUser.FullName, DateTime.UtcNow);
        await _incidents.AddTimelineEventAsync(timelineEvent, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return Result.Success(new IncidentTimelineEventDto(
            timelineEvent.Id,
            timelineEvent.EventType,
            timelineEvent.Message,
            timelineEvent.ActorUserId,
            timelineEvent.ActorName,
            timelineEvent.OccurredAtUtc));
    }
}
