export interface AuthTokenResponse {
  accessToken: string;
  refreshToken: string;
  accessTokenExpiresAtUtc: string;
  userId: string;
  workspaceId: string;
  workspaceName: string;
  fullName: string;
  email: string;
  role: string;
}

export interface WorkspaceMember {
  userId: string;
  fullName: string;
  email: string;
  role: string;
}

export interface ClientSummary {
  id: string;
  name: string;
  contactEmail: string;
  companyUrl?: string | null;
  notes?: string | null;
  isActive: boolean;
  totalMonitors: number;
  upMonitors: number;
  downMonitors: number;
  createdAtUtc: string;
}

export interface ClientPortalSettings {
  clientId: string;
  clientName: string;
  isPortalEnabled: boolean;
  portalSlug?: string | null;
  portalAccessToken?: string | null;
  portalPath?: string | null;
}

export type MonitorStatus = 'Pending' | 'Up' | 'Degraded' | 'Down' | 'Paused';
export type MonitorType = 'Website' | 'Api' | 'Keyword';
export type IncidentStatus = 'Open' | 'Investigating' | 'Resolved';
export type SslHealthStatus = 'NotApplicable' | 'Healthy' | 'ExpiringSoon' | 'Critical' | 'Expired' | 'Invalid' | 'Pending';

export interface MonitorSummary {
  id: string;
  clientId: string;
  clientName: string;
  name: string;
  url: string;
  monitorType: MonitorType;
  httpMethod: string;
  expectedStatusCode: number;
  expectedKeyword?: string | null;
  intervalSeconds: number;
  timeoutSeconds: number;
  failureThreshold: number;
  consecutiveFailures: number;
  currentStatus: MonitorStatus;
  isPaused: boolean;
  lastCheckedAtUtc?: string | null;
  nextCheckAtUtc: string;
  sslExpiresAtUtc?: string | null;
}

export interface MonitorCheckItem {
  id: string;
  isSuccess: boolean;
  statusCode?: number | null;
  responseTimeMs: number;
  failureType: string;
  diagnosticMessage?: string | null;
  checkedAtUtc: string;
}

export interface MonitorDetail {
  monitor: MonitorSummary;
  uptime24HoursPercent: number;
  uptime30DaysPercent: number;
  averageResponseTimeMs: number;
  recentChecks: MonitorCheckItem[];
}

export interface DailyUptimePoint {
  dateUtc: string;
  totalChecks: number;
  successfulChecks: number;
  uptimePercentage: number;
  averageResponseTimeMs: number;
  incidentCount: number;
  totalDowntimeSeconds: number;
}

export interface MonitorUptimeAnalytics {
  monitorId: string;
  monitorName: string;
  url: string;
  periodDays: number;
  uptimePercentage: number;
  totalChecks: number;
  failedChecks: number;
  averageResponseTimeMs: number;
  totalIncidents: number;
  totalDowntimeSeconds: number;
  dailyBreakdown: DailyUptimePoint[];
}

export interface AgencyOverview {
  totalClients: number;
  totalMonitors: number;
  monitorsUp: number;
  monitorsDegraded: number;
  monitorsDown: number;
  monitorsPaused: number;
  overallHealthPercentage: number;
  activeIncidents: Array<{
    incidentId: string;
    monitorId: string;
    monitorName: string;
    clientName: string;
    status: IncidentStatus;
    failureType: string;
    diagnosticSummary: string;
    suggestedAction: string;
    startedAtUtc: string;
  }>;
  expiringSslCertificates: Array<{
    monitorId: string;
    monitorName: string;
    clientName: string;
    sslExpiresAtUtc: string;
    daysRemaining: number;
  }>;
  clientHealth: Array<{
    clientId: string;
    clientName: string;
    totalMonitors: number;
    upCount: number;
    degradedCount: number;
    downCount: number;
  }>;
}

export interface IncidentSummary {
  id: string;
  monitorId: string;
  monitorName: string;
  clientId: string;
  clientName: string;
  status: IncidentStatus;
  failureType: string;
  httpStatusCode?: number | null;
  responseTimeMs?: number | null;
  diagnosticSummary: string;
  suggestedAction: string;
  assignedToUserId?: string | null;
  assignedToName?: string | null;
  startedAtUtc: string;
  resolvedAtUtc?: string | null;
  durationSeconds: number;
}

export interface IncidentDetail {
  incident: IncidentSummary;
  previousSuccessfulCheckAtUtc?: string | null;
  recentIncidentsCount30d: number;
  resolutionNote?: string | null;
  correlatedDeploymentId?: string | null;
  deploymentCorrelationSummary?: string | null;
  timeline: Array<{
    id: string;
    eventType: string;
    message: string;
    actorUserId?: string | null;
    actorName: string;
    occurredAtUtc: string;
  }>;
}

export interface MonitorSslStatus {
  monitorId: string;
  monitorName: string;
  clientId: string;
  clientName: string;
  url: string;
  healthStatus: SslHealthStatus;
  isValid?: boolean | null;
  issuer?: string | null;
  subject?: string | null;
  validFromUtc?: string | null;
  expiresAtUtc?: string | null;
  daysRemaining?: number | null;
  error?: string | null;
  lastCheckedAtUtc?: string | null;
}

export interface SslOverview {
  totalHttpsMonitors: number;
  healthyCount: number;
  expiringSoonCount: number;
  criticalCount: number;
  expiredCount: number;
  invalidCount: number;
  pendingCount: number;
  monitors: MonitorSslStatus[];
}

export interface MaintenanceLogItem {
  id: string;
  clientId: string;
  clientName: string;
  monitorId?: string | null;
  monitorName?: string | null;
  incidentId?: string | null;
  title: string;
  category: string;
  status: 'Planned' | 'InProgress' | 'Completed';
  description: string;
  workPerformed?: string | null;
  assignedToUserId?: string | null;
  assignedToName?: string | null;
  performedAtUtc: string;
  completedAtUtc?: string | null;
  timeSpentMinutes?: number | null;
  visibleToClient: boolean;
  createdAtUtc: string;
}

export interface MaintenanceWindowItem {
  id: string;
  scope: 'Workspace' | 'Client' | 'Monitor';
  clientId?: string | null;
  clientName?: string | null;
  monitorId?: string | null;
  monitorName?: string | null;
  title: string;
  description?: string | null;
  startsAtUtc: string;
  endsAtUtc: string;
  isCancelled: boolean;
  isCurrentlyActive: boolean;
  createdAtUtc: string;
}

export interface AlertChannelItem {
  id: string;
  clientId?: string | null;
  clientName?: string | null;
  name: string;
  channelType: 'Email' | 'Discord' | 'Slack' | 'Webhook';
  target: string;
  hasSigningSecret: boolean;
  notifyOnDown: boolean;
  notifyOnRecovery: boolean;
  notifyOnSslExpiry: boolean;
  isEnabled: boolean;
  createdAtUtc: string;
}

export interface AlertDeliveryLogItem {
  id: string;
  alertChannelId: string;
  channelName: string;
  channelType: string;
  monitorId?: string | null;
  incidentId?: string | null;
  eventType: string;
  isSuccess: boolean;
  attemptCount: number;
  httpStatusCode?: number | null;
  errorMessage?: string | null;
  sentAtUtc: string;
}

export interface StatusPageSummary {
  id: string;
  clientId?: string | null;
  clientName?: string | null;
  title: string;
  slug: string;
  description?: string | null;
  logoUrl?: string | null;
  brandColorHex: string;
  customDomain?: string | null;
  isPublic: boolean;
  accessToken?: string | null;
  isEnabled: boolean;
  monitorCount: number;
  createdAtUtc: string;
}

export interface PublicStatusPage {
  title: string;
  slug: string;
  description?: string | null;
  logoUrl?: string | null;
  brandColorHex: string;
  overallState: 'Operational' | 'Degraded' | 'MajorOutage';
  generatedAtUtc: string;
  monitors: Array<{
    monitorId: string;
    name: string;
    currentStatus: MonitorStatus;
    uptime30DaysPercent: number;
    lastCheckedAtUtc?: string | null;
    dailyHistory: DailyUptimePoint[];
  }>;
  activeIncidents: Array<{
    incidentId: string;
    monitorName: string;
    status: IncidentStatus;
    diagnosticSummary: string;
    startedAtUtc: string;
    resolvedAtUtc?: string | null;
  }>;
  scheduledMaintenance: Array<{
    title: string;
    description?: string | null;
    startsAtUtc: string;
    endsAtUtc: string;
    isCurrentlyActive: boolean;
  }>;
}

export interface ClientPortalOverview {
  agencyName: string;
  clientName: string;
  companyUrl?: string | null;
  periodDays: number;
  overallState: 'Operational' | 'Degraded' | 'MajorOutage';
  overallUptimePercentage: number;
  totalMonitors: number;
  monitorsUp: number;
  monitorsDown: number;
  generatedAtUtc: string;
  monitors: Array<{
    monitorId: string;
    name: string;
    url: string;
    currentStatus: MonitorStatus;
    uptimePercentage: number;
    averageResponseTimeMs: number;
    sslHealth: SslHealthStatus;
    sslExpiresAtUtc?: string | null;
    lastCheckedAtUtc?: string | null;
  }>;
  recentIncidents: Array<{
    incidentId: string;
    monitorName: string;
    status: IncidentStatus;
    failureType: string;
    diagnosticSummary: string;
    startedAtUtc: string;
    resolvedAtUtc?: string | null;
    durationSeconds: number;
  }>;
  maintenanceHistory: Array<{
    id: string;
    title: string;
    category: string;
    status: string;
    description: string;
    workPerformed?: string | null;
    performedAtUtc: string;
    completedAtUtc?: string | null;
    timeSpentMinutes?: number | null;
  }>;
}

export interface DeploymentEventItem {
  id: string;
  monitorId: string;
  monitorName: string;
  repositoryFullName: string;
  environment: string;
  commitSha: string;
  shortSha: string;
  commitMessage?: string | null;
  authorName?: string | null;
  branch?: string | null;
  deploymentUrl?: string | null;
  source: string;
  deployedAtUtc: string;
}

export interface WorkspaceSlaOverview {
  periodDays: number;
  totalMonitors: number;
  compliantCount: number;
  breachedCount: number;
  monitors: Array<{
    monitorId: string;
    monitorName: string;
    clientName: string;
    targetSlaPercent: number;
    actualUptimePercent: number;
    allowedDowntimeSeconds: number;
    consumedDowntimeSeconds: number;
    remainingErrorBudgetSeconds: number;
    isCompliant: boolean;
  }>;
}

export interface MaintenanceRecommendation {
  monitorId: string;
  monitorName: string;
  clientName: string;
  severity: 'Info' | 'Warning' | 'Critical';
  category: string;
  title: string;
  evidence: string;
  recommendedAction: string;
}

export interface ApiKeyItem {
  id: string;
  name: string;
  keyPrefix: string;
  scopes: string;
  expiresAtUtc?: string | null;
  lastUsedAtUtc?: string | null;
  isRevoked: boolean;
  createdAtUtc: string;
}

export interface PlanLimitInfo {
  plan: 'Free' | 'Freelancer' | 'Agency';
  displayName: string;
  monthlyPriceUsd: number;
  maxClients: number;
  maxMonitors: number;
  minIntervalSeconds: number;
  maxAlertChannels: number;
  maxStatusPages: number;
  maxApiKeys: number;
  dataRetentionDays: number;
}

export interface WorkspaceBillingUsage {
  workspaceId: string;
  workspaceName: string;
  plan: 'Free' | 'Freelancer' | 'Agency';
  planDisplayName: string;
  monthlyPriceUsd: number;
  subscriptionStatus: string;
  currentPeriodEndsAtUtc?: string | null;
  minCheckIntervalSeconds: number;
  dataRetentionDays: number;
  clients: { used: number; limit: number; remaining: number };
  monitors: { used: number; limit: number; remaining: number };
  alertChannels: { used: number; limit: number; remaining: number };
  statusPages: { used: number; limit: number; remaining: number };
  apiKeys: { used: number; limit: number; remaining: number };
}

export interface MonitorStatusBroadcast {
  workspaceId: string;
  clientId: string;
  monitorId: string;
  monitorName: string;
  status: MonitorStatus;
  statusCode?: number | null;
  responseTimeMs: number;
  failureType: string;
  diagnosticMessage?: string | null;
  checkedAtUtc: string;
}

export interface IncidentBroadcast {
  workspaceId: string;
  monitorId: string;
  incidentId: string;
  monitorName: string;
  status: IncidentStatus;
  failureType: string;
  diagnosticSummary: string;
  suggestedAction: string;
  occurredAtUtc: string;
}
