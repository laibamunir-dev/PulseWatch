import React, { useCallback, useEffect, useState } from 'react';
import {
  Activity,
  ExternalLink,
  Eye,
  Lock,
  Pause,
  Play,
  Plus,
  Trash2,
} from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type {
  ClientSummary,
  MonitorDetail,
  MonitorSummary,
  MonitorType,
  MonitorUptimeAnalytics,
} from '../types/api';
import {
  btnPrimary,
  btnSecondary,
  Card,
  formatRelativeTime,
  inputClass,
  LatencySparkline,
  Modal,
  StatusBadge,
  UptimeBarStrip,
} from '../components/UiPrimitives';

export function MonitorsPage() {
  const { pushToast, lastCheckEvent } = useRealtime();
  const [monitors, setMonitors] = useState<MonitorSummary[]>([]);
  const [clients, setClients] = useState<ClientSummary[]>([]);
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [loading, setLoading] = useState(true);

  const [createOpen, setCreateOpen] = useState(false);
  const [clientId, setClientId] = useState('');
  const [name, setName] = useState('');
  const [url, setUrl] = useState('https://');
  const [monitorType, setMonitorType] = useState<MonitorType>('Website');
  const [expectedKeyword, setExpectedKeyword] = useState('');
  const [intervalSeconds, setIntervalSeconds] = useState(60);
  const [failureThreshold, setFailureThreshold] = useState(2);
  const [error, setError] = useState<string | null>(null);
  const [submitting, setSubmitting] = useState(false);

  const [detailModal, setDetailModal] = useState<{
    detail: MonitorDetail;
    analytics: MonitorUptimeAnalytics | null;
  } | null>(null);

  const load = useCallback(async () => {
    try {
      const qs = statusFilter ? `?status=${statusFilter}` : '';
      const [mData, cData] = await Promise.all([
        apiRequest<MonitorSummary[]>(`/api/v1/monitors${qs}`),
        apiRequest<ClientSummary[]>('/api/v1/clients'),
      ]);
      setMonitors(mData);
      setClients(cData);
      if (!clientId && cData.length > 0) setClientId(cData[0].id);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load monitors.');
    } finally {
      setLoading(false);
    }
  }, [statusFilter, clientId, pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  useEffect(() => {
    if (lastCheckEvent) load();
  }, [lastCheckEvent, load]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await apiRequest('/api/v1/monitors', {
        method: 'POST',
        body: JSON.stringify({
          clientId,
          name,
          url,
          monitorType,
          httpMethod: 'GET',
          expectedStatusCode: 200,
          expectedKeyword: monitorType === 'Keyword' ? expectedKeyword : null,
          intervalSeconds,
          timeoutSeconds: 10,
          failureThreshold,
        }),
      });
      setName('');
      setUrl('https://');
      setExpectedKeyword('');
      setCreateOpen(false);
      pushToast('emerald', 'Monitor Created', `${name} is now scheduled for live checks.`);
      load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create monitor.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleTogglePause = async (m: MonitorSummary) => {
    try {
      await apiRequest(`/api/v1/monitors/${m.id}/pause`, {
        method: 'PATCH',
        body: JSON.stringify({ isPaused: !m.isPaused }),
      });
      pushToast('indigo', m.isPaused ? 'Resumed' : 'Paused', `${m.name} updated.`);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not update monitor.');
    }
  };

  const handleDelete = async (m: MonitorSummary) => {
    if (!window.confirm(`Delete monitor "${m.name}"?`)) return;
    try {
      await apiRequest(`/api/v1/monitors/${m.id}`, { method: 'DELETE' });
      pushToast('amber', 'Deleted', `${m.name} removed.`);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to delete monitor.');
    }
  };

  const handleInspectSsl = async (m: MonitorSummary) => {
    try {
      await apiRequest(`/api/v1/monitors/${m.id}/inspect-ssl`, { method: 'POST' });
      pushToast('emerald', 'SSL Inspected', `TLS certificate refreshed for ${m.name}.`);
      load();
    } catch (err) {
      pushToast('rose', 'SSL Inspection Failed', err instanceof Error ? err.message : 'Error inspecting SSL.');
    }
  };

  const openDetail = async (m: MonitorSummary) => {
    try {
      const [detail, analytics] = await Promise.all([
        apiRequest<MonitorDetail>(`/api/v1/monitors/${m.id}?recentChecks=25`),
        apiRequest<MonitorUptimeAnalytics>(`/api/v1/analytics/monitors/${m.id}?days=30`).catch(() => null),
      ]);
      setDetailModal({ detail, analytics });
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load monitor details.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Website & API Monitors</h1>
          <p className="mt-1 text-sm text-slate-400">
            SSRF-protected HTTP/HTTPS checks with automatic failure verification and live SignalR status.
          </p>
        </div>
        <div className="flex items-center gap-2.5">
          <select
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
            className="rounded-xl border border-slate-700/80 bg-[#0F1624] px-3 py-2 text-sm text-slate-200 focus:border-indigo-500 focus:outline-none"
          >
            <option value="">All Statuses</option>
            <option value="Up">Up</option>
            <option value="Degraded">Degraded</option>
            <option value="Down">Down</option>
            <option value="Paused">Paused</option>
          </select>
          <button onClick={() => setCreateOpen(true)} className={btnPrimary}>
            <Plus className="h-4 w-4" /> Add Monitor
          </button>
        </div>
      </div>

      {loading ? (
        <div className="text-sm text-slate-400">Loading monitors...</div>
      ) : monitors.length === 0 ? (
        <Card className="p-12 text-center">
          <Activity className="mx-auto h-10 w-10 text-slate-600" />
          <h3 className="mt-3 text-base font-semibold text-white">No monitors found</h3>
          <p className="mt-1 text-sm text-slate-400">
            {clients.length === 0
              ? 'Add a client first on the Clients page, then attach websites or APIs to monitor.'
              : 'Add your first website, REST API, or keyword monitor.'}
          </p>
          {clients.length > 0 && (
            <button onClick={() => setCreateOpen(true)} className={`${btnPrimary} mt-4`}>
              <Plus className="h-4 w-4" /> Add First Monitor
            </button>
          )}
        </Card>
      ) : (
        <Card className="overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-800 bg-slate-900/50 text-xs text-slate-400">
                <tr>
                  <th className="px-5 py-3.5 font-medium">Monitor</th>
                  <th className="px-4 py-3.5 font-medium">Client</th>
                  <th className="px-4 py-3.5 font-medium">Status</th>
                  <th className="px-4 py-3.5 font-medium">Interval</th>
                  <th className="px-4 py-3.5 font-medium">Last Check</th>
                  <th className="px-5 py-3.5 text-right font-medium">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/70">
                {monitors.map((m) => (
                  <tr key={m.id} className="hover:bg-slate-800/30">
                    <td className="px-5 py-4">
                      <button onClick={() => openDetail(m)} className="text-left cursor-pointer group">
                        <div className="font-semibold text-white group-hover:text-indigo-300">{m.name}</div>
                        <div className="mt-0.5 flex items-center gap-1.5 text-xs text-slate-400">
                          <span className="rounded bg-slate-800 px-1.5 py-0.5 font-mono text-[10px] text-slate-300">
                            {m.monitorType}
                          </span>
                          <span className="max-w-xs truncate">{m.url}</span>
                        </div>
                      </button>
                    </td>
                    <td className="px-4 py-4 text-slate-300">{m.clientName}</td>
                    <td className="px-4 py-4">
                      <StatusBadge status={m.currentStatus} />
                    </td>
                    <td className="px-4 py-4 font-mono text-xs text-slate-400">{m.intervalSeconds}s</td>
                    <td className="px-4 py-4 text-xs text-slate-400">{formatRelativeTime(m.lastCheckedAtUtc)}</td>
                    <td className="px-5 py-4">
                      <div className="flex items-center justify-end gap-1.5">
                        <button onClick={() => openDetail(m)} title="View metrics & checks" className="rounded-lg p-1.5 text-slate-400 hover:bg-slate-800 hover:text-white cursor-pointer">
                          <Eye className="h-4 w-4" />
                        </button>
                        {m.url.startsWith('https://') && (
                          <button onClick={() => handleInspectSsl(m)} title="Inspect SSL now" className="rounded-lg p-1.5 text-slate-400 hover:bg-indigo-500/15 hover:text-indigo-300 cursor-pointer">
                            <Lock className="h-4 w-4" />
                          </button>
                        )}
                        <button onClick={() => handleTogglePause(m)} title={m.isPaused ? 'Resume' : 'Pause'} className="rounded-lg p-1.5 text-slate-400 hover:bg-amber-500/15 hover:text-amber-300 cursor-pointer">
                          {m.isPaused ? <Play className="h-4 w-4" /> : <Pause className="h-4 w-4" />}
                        </button>
                        <button onClick={() => handleDelete(m)} title="Delete" className="rounded-lg p-1.5 text-slate-400 hover:bg-rose-500/15 hover:text-rose-400 cursor-pointer">
                          <Trash2 className="h-4 w-4" />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}

      {/* Create Monitor Modal */}
      <Modal open={createOpen} onClose={() => setCreateOpen(false)} title="Create New Monitor">
        <form onSubmit={handleCreate} className="space-y-4">
          {error && (
            <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300">
              {error}
            </div>
          )}
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Client</label>
            <select className={inputClass} value={clientId} onChange={(e) => setClientId(e.target.value)} required>
              {clients.map((c) => (
                <option key={c.id} value={c.id}>{c.name}</option>
              ))}
            </select>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Monitor Name</label>
            <input className={inputClass} value={name} onChange={(e) => setName(e.target.value)} required placeholder="TrackIt Production" />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">URL (HTTP / HTTPS)</label>
            <input className={inputClass} value={url} onChange={(e) => setUrl(e.target.value)} required placeholder="https://example.com" />
          </div>
          <div className="grid grid-cols-3 gap-3">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Type</label>
              <select className={inputClass} value={monitorType} onChange={(e) => setMonitorType(e.target.value as MonitorType)}>
                <option value="Website">Website</option>
                <option value="Api">REST API</option>
                <option value="Keyword">Keyword</option>
              </select>
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Interval (s)</label>
              <input type="number" min={30} max={3600} className={inputClass} value={intervalSeconds} onChange={(e) => setIntervalSeconds(Number(e.target.value))} />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Retries</label>
              <input type="number" min={1} max={5} className={inputClass} value={failureThreshold} onChange={(e) => setFailureThreshold(Number(e.target.value))} />
            </div>
          </div>
          {monitorType === 'Keyword' && (
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Expected Keyword</label>
              <input className={inputClass} value={expectedKeyword} onChange={(e) => setExpectedKeyword(e.target.value)} required placeholder="Welcome" />
            </div>
          )}
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setCreateOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" disabled={submitting} className={btnPrimary}>
              {submitting ? 'Creating...' : 'Create Monitor'}
            </button>
          </div>
        </form>
      </Modal>

      {/* Monitor Detail Modal */}
      <Modal
        open={!!detailModal}
        onClose={() => setDetailModal(null)}
        title={detailModal ? `${detailModal.detail.monitor.name} — Live Telemetry` : ''}
        maxWidth="max-w-3xl"
      >
        {detailModal && (
          <div className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-2">
              <a
                href={detailModal.detail.monitor.url}
                target="_blank"
                rel="noreferrer"
                className="inline-flex items-center gap-1.5 font-mono text-xs text-indigo-400 hover:underline"
              >
                {detailModal.detail.monitor.url} <ExternalLink className="h-3.5 w-3.5" />
              </a>
              <StatusBadge status={detailModal.detail.monitor.currentStatus} />
            </div>

            <div className="grid grid-cols-3 gap-3">
              <div className="rounded-xl border border-slate-800 bg-[#090D16] p-3.5">
                <div className="text-[11px] text-slate-400">24h Uptime</div>
                <div className="mt-1 text-xl font-bold text-emerald-400">
                  {detailModal.detail.uptime24HoursPercent.toFixed(2)}%
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-[#090D16] p-3.5">
                <div className="text-[11px] text-slate-400">30d Uptime</div>
                <div className="mt-1 text-xl font-bold text-white">
                  {detailModal.detail.uptime30DaysPercent.toFixed(2)}%
                </div>
              </div>
              <div className="rounded-xl border border-slate-800 bg-[#090D16] p-3.5">
                <div className="text-[11px] text-slate-400">Avg Latency</div>
                <div className="mt-1 text-xl font-bold text-indigo-300">
                  {detailModal.detail.averageResponseTimeMs.toFixed(0)} ms
                </div>
              </div>
            </div>

            <div className="rounded-xl border border-slate-800 bg-[#090D16] p-4">
              <div className="mb-2 text-xs font-medium text-slate-300">Response Time Trend (Recent Checks)</div>
              <LatencySparkline
                values={[...detailModal.detail.recentChecks].reverse().map((c) => c.responseTimeMs)}
              />
            </div>

            {detailModal.analytics && (
              <div className="rounded-xl border border-slate-800 bg-[#090D16] p-4">
                <div className="mb-2 flex items-center justify-between text-xs">
                  <span className="font-medium text-slate-300">30-Day Daily Uptime Strip</span>
                  <span className="text-slate-500">Hover bars for daily details</span>
                </div>
                <UptimeBarStrip days={detailModal.analytics.dailyBreakdown} />
              </div>
            )}

            <div>
              <div className="mb-2 text-xs font-semibold text-slate-300">Recent Ping Log</div>
              <div className="max-h-56 overflow-y-auto rounded-xl border border-slate-800 bg-[#090D16]">
                <table className="w-full text-left text-xs">
                  <thead className="border-b border-slate-800 text-slate-500">
                    <tr>
                      <th className="px-3 py-2">Result</th>
                      <th className="px-3 py-2">HTTP</th>
                      <th className="px-3 py-2">Latency</th>
                      <th className="px-3 py-2">Diagnostic</th>
                      <th className="px-3 py-2 text-right">Time</th>
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-800/60">
                    {detailModal.detail.recentChecks.map((c) => (
                      <tr key={c.id}>
                        <td className="px-3 py-2">
                          <span className={c.isSuccess ? 'text-emerald-400' : 'text-rose-400'}>
                            {c.isSuccess ? 'OK' : c.failureType}
                          </span>
                        </td>
                        <td className="px-3 py-2 font-mono text-slate-300">{c.statusCode ?? '—'}</td>
                        <td className="px-3 py-2 font-mono text-slate-300">{c.responseTimeMs} ms</td>
                        <td className="max-w-xs truncate px-3 py-2 text-slate-400">{c.diagnosticMessage || 'Healthy'}</td>
                        <td className="px-3 py-2 text-right text-slate-500">{formatRelativeTime(c.checkedAtUtc)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
