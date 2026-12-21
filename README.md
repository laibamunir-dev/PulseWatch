# PulseWatch

> **More than uptime monitoring.** A website reliability, actionable incident diagnostics, and client maintenance management platform for freelance developers and small agencies — built with **ASP.NET Core 8 (Clean Architecture + CQRS)**.

## Phase 1 Features Implemented
- **Multi-Tenant Agency Auth:** ASP.NET Core Identity + JWT Access Tokens + SHA-256 hashed Refresh Token rotation + Workspace isolation.
- **Client & Monitor Management:** Full CRUD for agency clients and Website / API / Keyword monitors with FluentValidation.
- **SSRF-Safe HTTP & SSL Checker:** Custom `SocketsHttpHandler.ConnectCallback` blocks loopback, RFC1918 private, and cloud metadata IPs (`169.254.169.254`), while capturing TLS certificate expiration dates.
- **Crash-Safe Distributed Scheduling:** PostgreSQL `FOR UPDATE SKIP LOCKED` atomic job claiming + `System.Threading.Channels` bounded producer/consumer worker pool.
- **Failure Verification & Actionable Diagnostics:** Fast 15-second verification re-check before declaring confirmed incidents, paired with structured failure classification (`DnsFailure`, `ConnectionTimeout`, `SslError`, `Http5xx`, `Http4xx`, `KeywordMismatch`) and investigation steps.
- **Agency Reliability Overview:** Single endpoint (`/api/v1/dashboard/overview`) aggregating client health, active incidents, and expiring SSL certificates.
- **Real-Time Updates:** Tenant-scoped SignalR Hub (`/hubs/monitoring`) pushing `MonitorChecked` and `IncidentChanged` events.

## Quick Start (Docker — Zero Local SDK Required)
```bash
docker compose up --build
```
- **Swagger UI:** http://localhost:8080/swagger
- **Health Check:** http://localhost:8080/health
- **SignalR Hub:** `ws://localhost:8080/hubs/monitoring?access_token=<JWT>`

## Running Locally with .NET 8 SDK
1. Install the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0).
2. Start PostgreSQL & Redis:
   ```bash
   docker compose up postgres redis -d
   ```
3. Run unit tests & start the API:
   ```bash
   dotnet test PulseWatch.sln
   dotnet run --project src/PulseWatch.Api
   ```

## Phase 2 Features Implemented
- **Full Incident Management Lifecycle:** Filterable incident history (`/api/v1/incidents`), detailed incident view with `PreviousSuccessfulCheckAtUtc` & 30-day recurrence count, developer assignment (`/assign`), status workflow (`Open → Investigating → Resolved`), and chronological audit timeline (`/notes`).
- **Planned Maintenance Windows:** Workspace-, Client-, or Monitor-scoped maintenance windows (`/api/v1/maintenance-windows`) that automatically suppress false-alarm incidents during planned downtime while still logging raw checks.
- **Dedicated SSL Certificate Monitoring:** SSRF-safe TLS `SslStream` inspector + background `SslMonitorWorkerService` capturing issuer, subject, validity window, chain errors, and agency-wide SSL health status (`/api/v1/monitors/ssl-status` & `/api/v1/monitors/{id}/inspect-ssl`).

## Phase 3 Features Implemented
- **Alerts & Notifications with Polly Resilience:** Configure Email, Discord, Slack, and HMAC-SHA256-signed Custom Webhooks (`/api/v1/alert-channels`), test channels on demand (`/test`), audit every delivery attempt (`/deliveries`), and automatically retry transient failures with Polly exponential backoff.
- **Public & Private Branded Status Pages:** Create agency-wide or client-specific branded status pages (`/api/v1/status-pages`) with custom slugs, colors, logos, optional private access tokens, and an anonymous live viewer (`/api/v1/public/status/{slug}`).
- **30/60/90-Day Uptime Analytics & Daily Rollups:** Hourly `DailyUptimeRollupWorkerService` pre-aggregates `DailyUptimeSummary` records, powering fast monitor and client reliability reports (`/api/v1/analytics/monitors/{id}` & `/api/v1/analytics/clients/{id}`).

## Phase 4 Features Implemented
- **Client Maintenance Management:** Track planned, in-progress, and completed maintenance activities (`/api/v1/maintenance-logs`), categorize work (`BugFix`, `SecurityPatch`, `SslRenewal`, etc.), link logs to specific monitors/incidents, log time spent, and control client visibility.
- **Read-Only Client Portal:** Enable/disable tokenized client portals (`/api/v1/clients/{id}/portal/enable`) giving clients zero-password read-only access (`/api/v1/portal/{portalSlug}?token=...`) to their live website health, uptime stats, recent incidents, and maintenance history.
- **Downloadable Branded PDF Reports (`QuestPDF`):** Generate executive A4 PDF reliability & maintenance reports for any client (`/api/v1/analytics/clients/{id}/report.pdf` and `/api/v1/portal/{portalSlug}/report.pdf`).

## Phase 5 Features Implemented
- **GitHub Deployment Webhooks & Deployment-to-Incident Correlation *(Differentiator #1)*:** Configure per-monitor GitHub webhooks (`/api/v1/monitors/{id}/github-webhook`) with HMAC-SHA256 `X-Hub-Signature-256` verification (`/api/v1/webhooks/github/{monitorId}`) or log CI/CD deploys via API (`/api/v1/deployments`). When an outage occurs within 45 minutes of a deployment, PulseWatch automatically correlates it on the incident timeline and enriches outgoing alerts.
- **SLA Error Budgets & Proactive Maintenance Recommendations:** Track per-monitor SLA targets (`/api/v1/intelligence/sla`) with allowed/consumed/remaining error budgets, and get automated maintenance recommendations (`/api/v1/intelligence/recommendations`) based on recurring outages, deployment regressions, SSL risks, SLA breaches, and slow latency.
- **Programmatic API Keys & Dual Authentication:** Create/revoke SHA-256 hashed API keys (`/api/v1/api-keys`) with `SmartAuth` PolicyScheme allowing every endpoint to authenticate seamlessly via either JWT Bearer tokens or `X-Api-Key` headers.

## Phase 6 Features Implemented
- **Subscription Plans & Usage Quotas:** Three SaaS tiers (`Free`, `Freelancer`, `Agency`) defined in `PlanCatalog`, enforced across Clients, Monitors (count + minimum check interval), Alert Channels, Status Pages, and API Keys, with billing usage & plan upgrade endpoints (`/api/v1/billing/plans`, `/usage`, `/plan`).
- **OpenTelemetry Observability & Deep Health Checks:** Distributed tracing (`PulseWatch.Monitoring` ActivitySource) and custom metrics (`pulsewatch.checks.executed`, `pulsewatch.checks.duration.ms`, `pulsewatch.incidents.opened`, `pulsewatch.incidents.resolved`) with optional OTLP export, plus `/health/live` and `/health/ready` (PostgreSQL connectivity) probes.
- **Production Hardening & CI:** Security response headers middleware, non-root `USER app` container runtime, VS Code REST Client collection (`PulseWatch.http`), and automated GitHub Actions CI (`.github/workflows/ci.yml`) running restore, build, unit tests, and Docker build on every push.

## Roadmap
- **Phase 1 (Done):** Auth, Workspaces, Clients, Monitors, SSRF-safe Background Worker, Failure Verification, Diagnostics, Agency Overview, SignalR.
- **Phase 2 (Done):** Incident assignment, status workflow & timeline, enriched diagnostics, Maintenance windows, dedicated SSL certificate monitoring.
- **Phase 3 (Done):** Email/Discord/Slack/Webhook alerts with Polly retries, Public/Private Status Pages, Daily Uptime Rollups & 30/60/90-day Analytics.
- **Phase 4 (Done):** Client Maintenance Logs, Read-Only Client Portal, Downloadable PDF Reports (`QuestPDF`).
- **Phase 5 (Done):** GitHub Deployment Webhooks, Deployment-to-Incident Correlation, SLA Compliance & Recommendations, Programmatic API Keys.
- **Phase 6 (Done):** Subscription Plans & Usage Quotas, OpenTelemetry Observability, Health Probes, Security Hardening, and GitHub Actions CI.
