using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;
using PulseWatch.Domain.Enums;
using PulseWatch.Domain.Policies;

namespace PulseWatch.Application.Features.Billing;

public sealed record ResourceQuotaDto(int Used, int Limit, int Remaining);

public sealed record WorkspaceBillingUsageDto(
    Guid WorkspaceId,
    string WorkspaceName,
    WorkspacePlan Plan,
    string PlanDisplayName,
    decimal MonthlyPriceUsd,
    SubscriptionStatus SubscriptionStatus,
    DateTime? CurrentPeriodEndsAtUtc,
    int MinCheckIntervalSeconds,
    int DataRetentionDays,
    ResourceQuotaDto Clients,
    ResourceQuotaDto Monitors,
    ResourceQuotaDto AlertChannels,
    ResourceQuotaDto StatusPages,
    ResourceQuotaDto ApiKeys);

public sealed record GetWorkspaceBillingUsageQuery : IRequest<Result<WorkspaceBillingUsageDto>>;

public sealed class GetWorkspaceBillingUsageQueryHandler
    : IRequestHandler<GetWorkspaceBillingUsageQuery, Result<WorkspaceBillingUsageDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;

    public GetWorkspaceBillingUsageQueryHandler(ICurrentUserService currentUser, IWorkspaceRepository workspaces)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
    }

    public async Task<Result<WorkspaceBillingUsageDto>> Handle(GetWorkspaceBillingUsageQuery request, CancellationToken ct)
    {
        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is null)
        {
            return Result.Failure<WorkspaceBillingUsageDto>(Error.NotFound("Workspace.NotFound", "Workspace was not found."));
        }

        var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
        var limits = PlanCatalog.GetLimits(workspace.Plan);

        return Result.Success(ToDto(workspace, limits, usage));
    }

    internal static WorkspaceBillingUsageDto ToDto(
        Domain.Entities.Workspace workspace,
        PlanLimits limits,
        WorkspaceUsageCounts usage) => new(
        workspace.Id,
        workspace.Name,
        workspace.Plan,
        limits.DisplayName,
        limits.MonthlyPriceUsd,
        workspace.SubscriptionStatus,
        workspace.CurrentPeriodEndsAtUtc,
        limits.MinIntervalSeconds,
        limits.DataRetentionDays,
        new ResourceQuotaDto(usage.ActiveClients, limits.MaxClients, Math.Max(0, limits.MaxClients - usage.ActiveClients)),
        new ResourceQuotaDto(usage.Monitors, limits.MaxMonitors, Math.Max(0, limits.MaxMonitors - usage.Monitors)),
        new ResourceQuotaDto(usage.AlertChannels, limits.MaxAlertChannels, Math.Max(0, limits.MaxAlertChannels - usage.AlertChannels)),
        new ResourceQuotaDto(usage.StatusPages, limits.MaxStatusPages, Math.Max(0, limits.MaxStatusPages - usage.StatusPages)),
        new ResourceQuotaDto(usage.ActiveApiKeys, limits.MaxApiKeys, Math.Max(0, limits.MaxApiKeys - usage.ActiveApiKeys)));
}

public sealed record ChangeWorkspacePlanCommand(
    WorkspacePlan TargetPlan,
    string? BillingCustomerId = null) : IRequest<Result<WorkspaceBillingUsageDto>>;

public sealed class ChangeWorkspacePlanCommandValidator : AbstractValidator<ChangeWorkspacePlanCommand>
{
    public ChangeWorkspacePlanCommandValidator()
    {
        RuleFor(x => x.TargetPlan).IsInEnum();
        RuleFor(x => x.BillingCustomerId).MaximumLength(128);
    }
}

public sealed class ChangeWorkspacePlanCommandHandler
    : IRequestHandler<ChangeWorkspacePlanCommand, Result<WorkspaceBillingUsageDto>>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IWorkspaceRepository _workspaces;
    private readonly IUnitOfWork _unitOfWork;

    public ChangeWorkspacePlanCommandHandler(
        ICurrentUserService currentUser,
        IWorkspaceRepository workspaces,
        IUnitOfWork unitOfWork)
    {
        _currentUser = currentUser;
        _workspaces = workspaces;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<WorkspaceBillingUsageDto>> Handle(ChangeWorkspacePlanCommand request, CancellationToken ct)
    {
        if (!string.Equals(_currentUser.Role, "Owner", StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<WorkspaceBillingUsageDto>(
                Error.Forbidden("Billing.OwnerOnly", "Only the agency workspace owner can change subscription plans."));
        }

        var workspace = await _workspaces.GetByIdAsync(_currentUser.WorkspaceId, ct);
        if (workspace is null)
        {
            return Result.Failure<WorkspaceBillingUsageDto>(Error.NotFound("Workspace.NotFound", "Workspace was not found."));
        }

        workspace.ChangePlan(
            request.TargetPlan,
            SubscriptionStatus.Active,
            request.BillingCustomerId,
            request.TargetPlan == WorkspacePlan.Free ? null : DateTime.UtcNow.AddDays(30));

        await _unitOfWork.SaveChangesAsync(ct);

        var usage = await _workspaces.GetUsageCountsAsync(workspace.Id, ct);
        var limits = PlanCatalog.GetLimits(workspace.Plan);
        return Result.Success(GetWorkspaceBillingUsageQueryHandler.ToDto(workspace, limits, usage));
    }
}
