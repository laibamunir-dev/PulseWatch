import React, { useEffect, useState } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { AlertTriangle, CheckCircle2, FileDown, Radio, Wrench } from 'lucide-react';
import { apiRequest, downloadPdfFile } from '../lib/api';
import type { ClientPortalOverview } from '../types/api';
import { btnPrimary, Card, formatDuration, StatusBadge } from '../components/UiPrimitives';

export function PublicClientPortalView() {
  const { portalSlug } = useParams();
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token');

  const [portal, setPortal] = useState<ClientPortalOverview | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!portalSlug) return;
    const qs = token ? `?token=${encodeURIComponent(token)}&days=30` : '?days=30';
    apiRequest<ClientPortalOverview>(`/api/v1/portal/${portalSlug}${qs}`, { skipAuth: true })
      .then(setPortal)
      .catch((err) => setError(err instanceof Error ? err.message : 'Client portal unavailable.'));
  }, [portalSlug, token]);

  const handleDownloadPdf = () => {
    if (!portalSlug || !token) return;
    downloadPdfFile(
      `/api/v1/portal/${portalSlug}/report.pdf?token=${encodeURIComponent(token)}&days=30`,
      `pulsewatch-${portalSlug}-30d-report.pdf`,
      true
    );
  };

  if (error) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#090D16] p-6">
        <Card className="max-w-md p-8 text-center">
          <AlertTriangle className="mx-auto h-10 w-10 text-rose-400" />
          <h1 className="mt-3 text-lg font-bold text-white">Portal Access Denied</h1>
          <p className="mt-1 text-sm text-slate-400">{error}</p>
        </Card>
      </div>
    );
  }

  if (!portal) {
    return <div className="flex min-h-screen items-center justify-center bg-[#090D16] text-sm text-slate-400">Loading client portal...</div>;
  }

  return (
    <div className="min-h-screen bg-[#090D16] px-4 py-10 text-slate-100">
      <div className="mx-auto max-w-5xl space-y-6">
        <div className="flex flex-wrap items-center justify-between gap-4">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-gradient-to-br from-indigo-500 to-cyan-400">
              <Radio className="h-5 w-5 text-white" />
            </div>
            <div>
              <div className="text-xs font-medium text-indigo-400">{portal.agencyName} • Client Portal</div>
              <h1 className="text-2xl font-bold text-white">{portal.clientName}</h1>
            </div>
          </div>
          <button onClick={handleDownloadPdf} className={btnPrimary}>
            <FileDown className="h-4 w-4" /> Download 30-Day PDF Report
          </button>
        </div>

        <div className="grid gap-4 sm:grid-cols-3">
          <Card className="p-5">
            <div className="text-xs text-slate-400">30-Day Uptime</div>
            <div className="mt-1 text-3xl font-bold text-emerald-400">{portal.overallUptimePercentage.toFixed(2)}%</div>
          </Card>
          <Card className="p-5">
            <div className="text-xs text-slate-400">Active Services</div>
            <div className="mt-1 text-3xl font-bold text-white">{portal.monitorsUp}/{portal.totalMonitors} Up</div>
          </Card>
          <Card className="p-5">
            <div className="text-xs text-slate-400">Maintenance Completed</div>
            <div className="mt-1 text-3xl font-bold text-indigo-300">{portal.maintenanceHistory.length}</div>
          </Card>
        </div>

        <Card className="p-5">
          <h2 className="mb-4 text-sm font-semibold text-white">Monitored Websites & APIs</h2>
          <div className="space-y-3">
            {portal.monitors.map((m) => (
              <div key={m.monitorId} className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-800 bg-[#090D16] p-4">
                <div>
                  <div className="font-semibold text-white">{m.name}</div>
                  <div className="text-xs text-slate-400">{m.url}</div>
                </div>
                <div className="flex flex-wrap items-center gap-3 text-xs">
                  <span className="font-mono text-emerald-400">{m.uptimePercentage.toFixed(2)}%</span>
                  <span className="font-mono text-slate-400">{m.averageResponseTimeMs.toFixed(0)} ms</span>
                  <StatusBadge status={m.sslHealth} />
                  <StatusBadge status={m.currentStatus} />
                </div>
              </div>
            ))}
          </div>
        </Card>

        <Card className="p-5">
          <div className="mb-4 flex items-center gap-2">
            <Wrench className="h-4 w-4 text-indigo-400" />
            <h2 className="text-sm font-semibold text-white">Maintenance & Reliability Work History</h2>
          </div>
          {portal.maintenanceHistory.length === 0 ? (
            <div className="text-sm text-slate-400">No maintenance logs recorded in the last 30 days.</div>
          ) : (
            <div className="space-y-3">
              {portal.maintenanceHistory.map((m) => (
                <div key={m.id} className="rounded-xl border border-slate-800 bg-[#090D16] p-4">
                  <div className="flex flex-wrap items-center justify-between gap-2">
                    <div className="flex items-center gap-2">
                      <StatusBadge status={m.status} />
                      <span className="font-semibold text-white">{m.title}</span>
                    </div>
                    <span className="text-xs text-slate-500">
                      {new Date(m.performedAtUtc).toLocaleDateString()}
                      {m.timeSpentMinutes ? ` • ${m.timeSpentMinutes} min` : ''}
                    </span>
                  </div>
                  <p className="mt-2 text-xs text-slate-300">{m.workPerformed || m.description}</p>
                </div>
              ))}
            </div>
          )}
        </Card>

        {portal.recentIncidents.length > 0 && (
          <Card className="p-5">
            <h2 className="mb-4 text-sm font-semibold text-white">Recent Incidents (Last 30 Days)</h2>
            <div className="space-y-2.5">
              {portal.recentIncidents.map((i) => (
                <div key={i.incidentId} className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-800 bg-[#090D16] p-3.5 text-xs">
                  <div>
                    <span className="font-semibold text-white">{i.monitorName}</span>
                    <span className="ml-2 text-slate-400">{i.diagnosticSummary}</span>
                  </div>
                  <div className="flex items-center gap-2">
                    <span className="font-mono text-slate-400">{formatDuration(i.durationSeconds)}</span>
                    <StatusBadge status={i.status} />
                  </div>
                </div>
              ))}
            </div>
          </Card>
        )}

        <div className="flex items-center justify-center gap-2 text-xs text-slate-500">
          <CheckCircle2 className="h-3.5 w-3.5 text-emerald-500" /> Powered by PulseWatch
        </div>
      </div>
    </div>
  );
}
