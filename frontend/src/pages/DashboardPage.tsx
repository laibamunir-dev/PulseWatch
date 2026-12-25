import React, { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Activity,
  AlertTriangle,
  ArrowRight,
  Building2,
  CheckCircle2,
  Lock,
  Radio,
  RefreshCw,
} from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { AgencyOverview } from '../types/api';
import { btnSecondary, Card, formatRelativeTime, StatusBadge } from '../components/UiPrimitives';

export function DashboardPage() {
  const { connected, liveFeed, lastCheckEvent, lastIncidentEvent } = useRealtime();
  const [overview, setOverview] = useState<AgencyOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const data = await apiRequest<AgencyOverview>('/api/v1/dashboard/overview');
      setOverview(data);
      setError(null);
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to load agency overview.');
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  // Refresh metrics smoothly whenever a SignalR event arrives
  useEffect(() => {
    if (lastCheckEvent || lastIncidentEvent) {
      load();
    }
  }, [lastCheckEvent, lastIncidentEvent, load]);

  return (
    <div className="space-y-6">
      {/* Header */}
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold tracking-tight text-white">Agency Reliability Overview</h1>
          <p className="mt-1 text-sm text-slate-400">
            Real-time health, active incidents, and SSL posture across all managed clients.
          </p>
        </div>
        <div className="flex items-center gap-2.5">
          <button onClick={load} className={btnSecondary}>
            <RefreshCw className="h-4 w-4" />
            Refresh
          </button>
          <Link
            to="/monitors"
            className="inline-flex items-center gap-2 rounded-xl bg-indigo-600 px-4 py-2 text-sm font-medium text-white shadow-lg shadow-indigo-600/20 hover:bg-indigo-500"
          >
            + Add Monitor
          </Link>
        </div>
      </div>

      {error && (
        <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-300">
          {error}
        </div>
      )}

      {/* KPI Cards */}
      <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
        <Card className="p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Overall Fleet Health</span>
            <CheckCircle2 className="h-4 w-4 text-emerald-400" />
          </div>
          <div className="mt-3 flex items-baseline gap-2">
            <span className="text-3xl font-bold text-white">
              {loading ? '—' : `${overview?.overallHealthPercentage.toFixed(1)}%`}
            </span>
            <span className="text-xs text-emerald-400">
              {overview?.monitorsUp ?? 0}/{overview?.totalMonitors ?? 0} Up
            </span>
          </div>
          <div className="mt-2 h-1.5 w-full overflow-hidden rounded-full bg-slate-800">
            <div
              className="h-full rounded-full bg-gradient-to-r from-emerald-500 to-cyan-400 transition-all"
              style={{ width: `${overview?.overallHealthPercentage ?? 0}%` }}
            />
          </div>
        </Card>

        <Card className="p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Active Incidents</span>
            <AlertTriangle className={`h-4 w-4 ${(overview?.activeIncidents.length ?? 0) > 0 ? 'text-rose-400' : 'text-slate-500'}`} />
          </div>
          <div className="mt-3 flex items-baseline gap-2">
            <span className="text-3xl font-bold text-white">{overview?.activeIncidents.length ?? 0}</span>
            <span className="text-xs text-slate-400">
              {overview?.monitorsDown ?? 0} Down • {overview?.monitorsDegraded ?? 0} Degraded
            </span>
          </div>
          <Link to="/incidents" className="mt-2 inline-flex items-center gap-1 text-xs font-medium text-indigo-400 hover:text-indigo-300">
            Open incident triage <ArrowRight className="h-3 w-3" />
          </Link>
        </Card>

        <Card className="p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Managed Clients</span>
            <Building2 className="h-4 w-4 text-indigo-400" />
          </div>
          <div className="mt-3 flex items-baseline gap-2">
            <span className="text-3xl font-bold text-white">{overview?.totalClients ?? 0}</span>
            <span className="text-xs text-slate-400">{overview?.totalMonitors ?? 0} total monitors</span>
          </div>
          <Link to="/clients" className="mt-2 inline-flex items-center gap-1 text-xs font-medium text-indigo-400 hover:text-indigo-300">
            Manage clients & portals <ArrowRight className="h-3 w-3" />
          </Link>
        </Card>

        <Card className="p-5">
          <div className="flex items-center justify-between">
            <span className="text-xs font-medium text-slate-400">Expiring SSL (&le;14d)</span>
            <Lock className={`h-4 w-4 ${(overview?.expiringSslCertificates.length ?? 0) > 0 ? 'text-amber-400' : 'text-emerald-400'}`} />
          </div>
          <div className="mt-3 flex items-baseline gap-2">
            <span className="text-3xl font-bold text-white">{overview?.expiringSslCertificates.length ?? 0}</span>
            <span className="text-xs text-slate-400">certificates need attention</span>
          </div>
          <Link to="/ssl" className="mt-2 inline-flex items-center gap-1 text-xs font-medium text-indigo-400 hover:text-indigo-300">
            Inspect SSL certificates <ArrowRight className="h-3 w-3" />
          </Link>
        </Card>
      </div>

      {/* Main Split Grid */}
      <div className="grid gap-6 lg:grid-cols-3">
        {/* Left 2 cols: Active Incidents + Client Health */}
        <div className="space-y-6 lg:col-span-2">
          <Card className="p-5">
            <div className="mb-4 flex items-center justify-between">
              <h2 className="text-sm font-semibold text-white">Active Incidents & Actionable Diagnostics</h2>
              <Link to="/incidents" className="text-xs text-indigo-400 hover:text-indigo-300">
                View all
              </Link>
            </div>

            {!overview || overview.activeIncidents.length === 0 ? (
              <div className="flex items-center gap-3 rounded-xl border border-emerald-500/20 bg-emerald-500/5 p-4 text-sm text-emerald-300">
                <CheckCircle2 className="h-5 w-5 shrink-0" />
                All monitored client websites and APIs are operational with zero open incidents.
              </div>
            ) : (
              <div className="space-y-3">
                {overview.activeIncidents.map((inc) => (
                  <div
                    key={inc.incidentId}
                    className="rounded-xl border border-rose-500/25 bg-rose-500/5 p-4"
                  >
                    <div className="flex flex-wrap items-center justify-between gap-2">
                      <div className="flex items-center gap-2">
                        <StatusBadge status={inc.status} />
                        <span className="font-semibold text-white">{inc.monitorName}</span>
                        <span className="text-xs text-slate-400">({inc.clientName})</span>
                      </div>
                      <span className="text-xs text-slate-400">{formatRelativeTime(inc.startedAtUtc)}</span>
                    </div>
                    <p className="mt-2 text-xs text-rose-200">{inc.diagnosticSummary}</p>
                    <p className="mt-1 text-xs text-slate-400">
                      <span className="font-medium text-slate-300">Suggested Fix:</span> {inc.suggestedAction}
                    </p>
                  </div>
                ))}
              </div>
            )}
          </Card>

          <Card className="p-5">
            <div className="mb-4 flex items-center justify-between">
              <h2 className="text-sm font-semibold text-white">Client Portfolio Health</h2>
              <Link to="/clients" className="text-xs text-indigo-400 hover:text-indigo-300">
                Manage clients
              </Link>
            </div>

            {!overview || overview.clientHealth.length === 0 ? (
              <div className="rounded-xl border border-dashed border-slate-800 p-8 text-center text-sm text-slate-400">
                No clients yet.{' '}
                <Link to="/clients" className="font-medium text-indigo-400 hover:underline">
                  Add your first agency client
                </Link>{' '}
                to start monitoring.
              </div>
            ) : (
              <div className="overflow-x-auto">
                <table className="w-full text-left text-sm">
                  <thead>
                    <tr className="border-b border-slate-800 text-xs text-slate-400">
                      <th className="pb-2.5 font-medium">Client</th>
                      <th className="pb-2.5 font-medium">Monitors</th>
                      <th className="pb-2.5 font-medium">Up</th>
                      <th className="pb-2.5 font-medium">Degraded</th>
                      <th className="pb-2.5 font-medium">Down</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-800/60">
                    {overview.clientHealth.map((c) => (
                      <tr key={c.clientId} className="hover:bg-slate-800/30">
                        <td className="py-3 font-medium text-slate-200">{c.clientName}</td>
                        <td className="py-3 text-slate-400">{c.totalMonitors}</td>
                        <td className="py-3 text-emerald-400">{c.upCount}</td>
                        <td className="py-3 text-amber-400">{c.degradedCount}</td>
                        <td className="py-3 text-rose-400">{c.downCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </div>

        {/* Right col: Live SignalR Feed */}
        <Card className="flex flex-col p-5">
          <div className="mb-4 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Radio className={`h-4 w-4 ${connected ? 'text-emerald-400 animate-pulse' : 'text-amber-400'}`} />
              <h2 className="text-sm font-semibold text-white">Live SignalR Feed</h2>
            </div>
            <span className="text-[11px] text-slate-400">{connected ? 'Streaming' : 'Reconnecting'}</span>
          </div>

          {liveFeed.length === 0 ? (
            <div className="flex flex-1 flex-col items-center justify-center rounded-xl border border-dashed border-slate-800 p-6 text-center">
              <Activity className="h-8 w-8 text-slate-600" />
              <p className="mt-2 text-xs text-slate-400">
                Waiting for the background worker to complete its next check cycle...
              </p>
            </div>
          ) : (
            <div className="max-h-[460px] space-y-2.5 overflow-y-auto pr-1">
              {liveFeed.map((ev) => (
                <div
                  key={ev.id}
                  className="rounded-xl border border-slate-800/80 bg-[#090D16]/70 p-3"
                >
                  <div className="flex items-center justify-between gap-2">
                    <span className="truncate text-xs font-semibold text-slate-200">{ev.title}</span>
                    <StatusBadge status={ev.status} />
                  </div>
                  <div className="mt-1 text-[11px] text-slate-400">{ev.detail}</div>
                  <div className="mt-1 text-[10px] text-slate-500">{formatRelativeTime(ev.timestampUtc)}</div>
                </div>
              ))}
            </div>
          )}
        </Card>
      </div>
    </div>
  );
}
