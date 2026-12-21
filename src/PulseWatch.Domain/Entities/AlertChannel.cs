using PulseWatch.Domain.Enums;

namespace PulseWatch.Domain.Entities;

public sealed class AlertChannel : BaseEntity
{
    public Guid WorkspaceId { get; private set; }
    public Guid? ClientId { get; private set; }
    public string Name { get; private set; } = default!;
    public AlertChannelType ChannelType { get; private set; }
    public string Target { get; private set; } = default!;
    public string? SigningSecret { get; private set; }
    public bool NotifyOnDown { get; private set; } = true;
    public bool NotifyOnRecovery { get; private set; } = true;
    public bool NotifyOnSslExpiry { get; private set; } = true;
    public bool IsEnabled { get; private set; } = true;

    public Workspace Workspace { get; private set; } = default!;
    public Client? Client { get; private set; }

    private AlertChannel() { }

    public AlertChannel(
        Guid workspaceId,
        Guid? clientId,
        string name,
        AlertChannelType channelType,
        string target,
        string? signingSecret = null,
        bool notifyOnDown = true,
        bool notifyOnRecovery = true,
        bool notifyOnSslExpiry = true)
    {
        WorkspaceId = workspaceId;
        ClientId = clientId;
        Name = name.Trim();
        ChannelType = channelType;
        Target = target.Trim();
        SigningSecret = string.IsNullOrWhiteSpace(signingSecret) ? null : signingSecret.Trim();
        NotifyOnDown = notifyOnDown;
        NotifyOnRecovery = notifyOnRecovery;
        NotifyOnSslExpiry = notifyOnSslExpiry;
    }

    public void Update(
        string name,
        string target,
        string? signingSecret,
        bool notifyOnDown,
        bool notifyOnRecovery,
        bool notifyOnSslExpiry,
        bool isEnabled)
    {
        Name = name.Trim();
        Target = target.Trim();
        SigningSecret = string.IsNullOrWhiteSpace(signingSecret) ? null : signingSecret.Trim();
        NotifyOnDown = notifyOnDown;
        NotifyOnRecovery = notifyOnRecovery;
        NotifyOnSslExpiry = notifyOnSslExpiry;
        IsEnabled = isEnabled;
        MarkUpdated();
    }

    public bool ShouldReceive(Guid workspaceId, Guid clientId, AlertEventType eventType)
    {
        if (!IsEnabled || WorkspaceId != workspaceId)
        {
            return false;
        }

        if (ClientId.HasValue && ClientId.Value != clientId)
        {
            return false;
        }

        return eventType switch
        {
            AlertEventType.MonitorDown => NotifyOnDown,
            AlertEventType.MonitorRecovered => NotifyOnRecovery,
            AlertEventType.SslExpiring => NotifyOnSslExpiry,
            AlertEventType.TestAlert => true,
            _ => false
        };
    }
}
