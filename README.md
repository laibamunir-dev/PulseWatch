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

## Roadmap
- **Phase 1 (Done):** Auth, Workspaces, Clients, Monitors, SSRF-safe Background Worker, Failure Verification, Diagnostics, Agency Overview, SignalR.
- **Phase 2 (Done):** Incident assignment, status workflow & timeline, enriched diagnostics, Maintenance windows, dedicated SSL certificate monitoring.
- **Phase 3:** Alert Dispatchers (Email, Discord, Slack, Webhooks with Polly retry), Public/Private Status Pages, Daily Uptime Rollups.
- **Phase 4:** Client Maintenance Logs, Read-Only Client Portal, Downloadable PDF Reports (QuestPDF).
- **Phase 5:** GitHub Deployment Webhooks + Deployment-to-Incident Correlation, API Keys & Public API.
- **Phase 6:** Plans/Usage Limits & Production Deployment.
