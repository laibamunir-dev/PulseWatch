using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using PulseWatch.Domain.Entities;
using PulseWatch.Infrastructure.Identity;

namespace PulseWatch.Infrastructure.Persistence;

public sealed class PulseWatchDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    public PulseWatchDbContext(DbContextOptions<PulseWatchDbContext> options) : base(options) { }

    public DbSet<Workspace> Workspaces => Set<Workspace>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<MonitorTarget> Monitors => Set<MonitorTarget>();
    public DbSet<MonitorCheck> MonitorChecks => Set<MonitorCheck>();
    public DbSet<Incident> Incidents => Set<Incident>();
    public DbSet<IncidentTimelineEvent> IncidentTimelineEvents => Set<IncidentTimelineEvent>();
    public DbSet<MaintenanceWindow> MaintenanceWindows => Set<MaintenanceWindow>();
    public DbSet<AlertChannel> AlertChannels => Set<AlertChannel>();
    public DbSet<AlertDeliveryLog> AlertDeliveryLogs => Set<AlertDeliveryLog>();
    public DbSet<StatusPage> StatusPages => Set<StatusPage>();
    public DbSet<StatusPageMonitor> StatusPageMonitors => Set<StatusPageMonitor>();
    public DbSet<DailyUptimeSummary> DailyUptimeSummaries => Set<DailyUptimeSummary>();
    public DbSet<MaintenanceLog> MaintenanceLogs => Set<MaintenanceLog>();
    public DbSet<DeploymentEvent> DeploymentEvents => Set<DeploymentEvent>();
    public DbSet<GitHubWebhookConfig> GitHubWebhookConfigs => Set<GitHubWebhookConfig>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Workspace>(entity =>
        {
            entity.ToTable("workspaces");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(140).IsRequired();
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.Property(x => x.Plan).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.SubscriptionStatus).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.BillingCustomerId).HasMaxLength(128);
        });

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(32).IsRequired();
            entity.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Client>(entity =>
        {
            entity.ToTable("clients");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.ContactEmail).HasMaxLength(256).IsRequired();
            entity.Property(x => x.CompanyUrl).HasMaxLength(500);
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.PortalSlug).HasMaxLength(140);
            entity.Property(x => x.PortalAccessToken).HasMaxLength(128);
            entity.HasIndex(x => new { x.WorkspaceId, x.IsActive });
            entity.HasIndex(x => x.PortalSlug).IsUnique();

            entity.HasOne(x => x.Workspace)
                .WithMany(w => w.Clients)
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MonitorTarget>(entity =>
        {
            entity.ToTable("monitors");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasColumnName("id");
            entity.Property(x => x.WorkspaceId).HasColumnName("workspace_id");
            entity.Property(x => x.ClientId).HasColumnName("client_id");
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Url).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.MonitorType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.HttpMethod).HasMaxLength(10).IsRequired();
            entity.Property(x => x.ExpectedKeyword).HasMaxLength(256);
            entity.Property(x => x.CurrentStatus).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.IsPaused).HasColumnName("is_paused");
            entity.Property(x => x.NextCheckAtUtc).HasColumnName("next_check_at_utc");
            entity.Property(x => x.SslIssuer).HasMaxLength(300);
            entity.Property(x => x.SslSubject).HasMaxLength(300);
            entity.Property(x => x.SslError).HasMaxLength(512);

            entity.HasIndex(x => new { x.WorkspaceId, x.ClientId });
            entity.HasIndex(x => new { x.IsPaused, x.NextCheckAtUtc });

            entity.HasOne(x => x.Workspace)
                .WithMany(w => w.Monitors)
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany(c => c.Monitors)
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MonitorCheck>(entity =>
        {
            entity.ToTable("monitor_checks");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FailureType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.DiagnosticMessage).HasMaxLength(512);

            entity.HasIndex(x => new { x.MonitorId, x.CheckedAtUtc }).IsDescending(false, true);

            entity.HasOne(x => x.Monitor)
                .WithMany(m => m.Checks)
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Incident>(entity =>
        {
            entity.ToTable("incidents");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.FailureType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.DiagnosticSummary).HasMaxLength(512).IsRequired();
            entity.Property(x => x.SuggestedAction).HasMaxLength(512).IsRequired();
            entity.Property(x => x.AssignedToName).HasMaxLength(120);
            entity.Property(x => x.ResolutionNote).HasMaxLength(1000);
            entity.Property(x => x.DeploymentCorrelationSummary).HasMaxLength(600);

            entity.HasIndex(x => new { x.WorkspaceId, x.Status });
            entity.HasIndex(x => new { x.MonitorId, x.Status });

            entity.HasOne(x => x.Monitor)
                .WithMany(m => m.Incidents)
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.CorrelatedDeployment)
                .WithMany()
                .HasForeignKey(x => x.CorrelatedDeploymentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<IncidentTimelineEvent>(entity =>
        {
            entity.ToTable("incident_timeline_events");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Message).HasMaxLength(1500).IsRequired();
            entity.Property(x => x.ActorName).HasMaxLength(120).IsRequired();

            entity.HasIndex(x => new { x.IncidentId, x.OccurredAtUtc });

            entity.HasOne(x => x.Incident)
                .WithMany(i => i.TimelineEvents)
                .HasForeignKey(x => x.IncidentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MaintenanceWindow>(entity =>
        {
            entity.ToTable("maintenance_windows");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Scope).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Title).HasMaxLength(140).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);

            entity.HasIndex(x => new { x.WorkspaceId, x.IsCancelled, x.StartsAtUtc, x.EndsAtUtc });

            entity.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Monitor)
                .WithMany()
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RefreshToken>(entity =>
        {
            entity.ToTable("refresh_tokens");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.TokenHash).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.TokenHash).IsUnique();
            entity.HasIndex(x => x.UserId);
        });

        builder.Entity<AlertChannel>(entity =>
        {
            entity.ToTable("alert_channels");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(120).IsRequired();
            entity.Property(x => x.ChannelType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Target).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.SigningSecret).HasMaxLength(256);
            entity.HasIndex(x => new { x.WorkspaceId, x.IsEnabled });

            entity.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<AlertDeliveryLog>(entity =>
        {
            entity.ToTable("alert_delivery_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EventType).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.ErrorMessage).HasMaxLength(1000);
            entity.HasIndex(x => new { x.WorkspaceId, x.SentAtUtc }).IsDescending(false, true);
            entity.HasIndex(x => new { x.MonitorId, x.EventType, x.SentAtUtc });

            entity.HasOne(x => x.AlertChannel)
                .WithMany()
                .HasForeignKey(x => x.AlertChannelId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StatusPage>(entity =>
        {
            entity.ToTable("status_pages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Slug).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(500);
            entity.Property(x => x.LogoUrl).HasMaxLength(500);
            entity.Property(x => x.BrandColorHex).HasMaxLength(16).IsRequired();
            entity.Property(x => x.CustomDomain).HasMaxLength(255);
            entity.Property(x => x.AccessToken).HasMaxLength(128);
            entity.HasIndex(x => x.Slug).IsUnique();
            entity.HasIndex(x => x.WorkspaceId);

            entity.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<StatusPageMonitor>(entity =>
        {
            entity.ToTable("status_page_monitors");
            entity.HasKey(x => new { x.StatusPageId, x.MonitorId });

            entity.HasOne(x => x.StatusPage)
                .WithMany(p => p.Monitors)
                .HasForeignKey(x => x.StatusPageId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Monitor)
                .WithMany()
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DailyUptimeSummary>(entity =>
        {
            entity.ToTable("daily_uptime_summaries");
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.MonitorId, x.DateUtc }).IsUnique();

            entity.HasOne(x => x.Monitor)
                .WithMany()
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<MaintenanceLog>(entity =>
        {
            entity.ToTable("maintenance_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Category).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(32);
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.WorkPerformed).HasMaxLength(3000);
            entity.Property(x => x.AssignedToName).HasMaxLength(120);

            entity.HasIndex(x => new { x.WorkspaceId, x.ClientId, x.PerformedAtUtc }).IsDescending(false, false, true);

            entity.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Client)
                .WithMany()
                .HasForeignKey(x => x.ClientId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(x => x.Monitor)
                .WithMany()
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(x => x.Incident)
                .WithMany()
                .HasForeignKey(x => x.IncidentId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DeploymentEvent>(entity =>
        {
            entity.ToTable("deployment_events");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RepositoryFullName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Environment).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CommitSha).HasMaxLength(64).IsRequired();
            entity.Property(x => x.CommitMessage).HasMaxLength(500);
            entity.Property(x => x.AuthorName).HasMaxLength(120);
            entity.Property(x => x.Branch).HasMaxLength(100);
            entity.Property(x => x.DeploymentUrl).HasMaxLength(500);
            entity.Property(x => x.Source).HasConversion<string>().HasMaxLength(32);

            entity.HasIndex(x => new { x.MonitorId, x.DeployedAtUtc }).IsDescending(false, true);
            entity.HasIndex(x => new { x.WorkspaceId, x.DeployedAtUtc }).IsDescending(false, true);

            entity.HasOne(x => x.Monitor)
                .WithMany()
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<GitHubWebhookConfig>(entity =>
        {
            entity.ToTable("github_webhook_configs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.RepositoryFullName).HasMaxLength(200).IsRequired();
            entity.Property(x => x.BranchFilter).HasMaxLength(100);
            entity.Property(x => x.EnvironmentFilter).HasMaxLength(64);
            entity.Property(x => x.WebhookSecret).HasMaxLength(128).IsRequired();
            entity.HasIndex(x => x.MonitorId).IsUnique();

            entity.HasOne(x => x.Monitor)
                .WithMany()
                .HasForeignKey(x => x.MonitorId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ApiKey>(entity =>
        {
            entity.ToTable("api_keys");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Name).HasMaxLength(100).IsRequired();
            entity.Property(x => x.KeyPrefix).HasMaxLength(32).IsRequired();
            entity.Property(x => x.KeyHash).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Scopes).HasMaxLength(200).IsRequired();
            entity.HasIndex(x => x.KeyHash).IsUnique();
            entity.HasIndex(x => x.WorkspaceId);

            entity.HasOne(x => x.Workspace)
                .WithMany()
                .HasForeignKey(x => x.WorkspaceId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
