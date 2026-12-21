using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class Workspace : BaseEntity
{
    public string Name { get; private set; } = default!;
    public string Slug { get; private set; } = default!;
    public WorkspacePlan Plan { get; private set; } = WorkspacePlan.Free;
    public SubscriptionStatus SubscriptionStatus { get; private set; } = SubscriptionStatus.Active;
    public string? BillingCustomerId { get; private set; }
    public DateTime? CurrentPeriodEndsAtUtc { get; private set; }

    public ICollection<Client> Clients { get; private set; } = new List<Client>();
    public ICollection<MonitorTarget> Monitors { get; private set; } = new List<MonitorTarget>();

    private Workspace() { }

    public Workspace(string name, string slug, WorkspacePlan plan = WorkspacePlan.Free)
    {
        Name = name.Trim();
        Slug = slug.Trim().ToLowerInvariant();
        Plan = plan;
    }

    public void ChangePlan(
        WorkspacePlan newPlan,
        SubscriptionStatus status = SubscriptionStatus.Active,
        string? billingCustomerId = null,
        DateTime? currentPeriodEndsAtUtc = null)
    {
        Plan = newPlan;
        SubscriptionStatus = status;

        if (!string.IsNullOrWhiteSpace(billingCustomerId))
        {
            BillingCustomerId = billingCustomerId.Trim();
        }

        CurrentPeriodEndsAtUtc = newPlan == WorkspacePlan.Free
            ? null
            : currentPeriodEndsAtUtc ?? DateTime.UtcNow.AddDays(30);

        MarkUpdated();
    }
}
