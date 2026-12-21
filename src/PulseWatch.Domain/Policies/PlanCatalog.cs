using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Policies;

public sealed record PlanLimits(
    WorkspacePlan Plan,
    string DisplayName,
    decimal MonthlyPriceUsd,
    int MaxClients,
    int MaxMonitors,
    int MinIntervalSeconds,
    int MaxAlertChannels,
    int MaxStatusPages,
    int MaxApiKeys,
    int DataRetentionDays);

public static class PlanCatalog
{
    private static readonly Dictionary<WorkspacePlan, PlanLimits> Plans = new()
    {
        [WorkspacePlan.Free] = new PlanLimits(
            Plan: WorkspacePlan.Free,
            DisplayName: "Free Starter",
            MonthlyPriceUsd: 0m,
            MaxClients: 3,
            MaxMonitors: 5,
            MinIntervalSeconds: 60,
            MaxAlertChannels: 2,
            MaxStatusPages: 1,
            MaxApiKeys: 2,
            DataRetentionDays: 30),

        [WorkspacePlan.Freelancer] = new PlanLimits(
            Plan: WorkspacePlan.Freelancer,
            DisplayName: "Freelancer Pro",
            MonthlyPriceUsd: 19m,
            MaxClients: 15,
            MaxMonitors: 30,
            MinIntervalSeconds: 60,
            MaxAlertChannels: 10,
            MaxStatusPages: 5,
            MaxApiKeys: 10,
            DataRetentionDays: 90),

        [WorkspacePlan.Agency] = new PlanLimits(
            Plan: WorkspacePlan.Agency,
            DisplayName: "Agency Scale",
            MonthlyPriceUsd: 49m,
            MaxClients: 200,
            MaxMonitors: 500,
            MinIntervalSeconds: 30,
            MaxAlertChannels: 50,
            MaxStatusPages: 50,
            MaxApiKeys: 50,
            DataRetentionDays: 365)
    };

    public static PlanLimits GetLimits(WorkspacePlan plan) =>
        Plans.TryGetValue(plan, out var limits) ? limits : Plans[WorkspacePlan.Free];

    public static IReadOnlyList<PlanLimits> GetAll() =>
        [Plans[WorkspacePlan.Free], Plans[WorkspacePlan.Freelancer], Plans[WorkspacePlan.Agency]];
}
