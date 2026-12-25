import React, { useCallback, useEffect, useState } from 'react';
import { CalendarClock, CheckCircle2, Plus, Trash2, Wrench } from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { ClientSummary, MaintenanceLogItem, MaintenanceWindowItem, MonitorSummary } from '../types/api';
import { btnPrimary, btnSecondary, Card, inputClass, Modal, StatusBadge } from '../components/UiPrimitives';

export function MaintenancePage() {
  const { pushToast } = useRealtime();
  const [tab, setTab] = useState<'logs' | 'windows'>('logs');
  const [logs, setLogs] = useState<MaintenanceLogItem[]>([]);
  const [windows, setWindows] = useState<MaintenanceWindowItem[]>([]);
  const [clients, setClients] = useState<ClientSummary[]>([]);
  const [monitors, setMonitors] = useState<MonitorSummary[]>([]);

  const [logModalOpen, setLogModalOpen] = useState(false);
  const [winModalOpen, setWinModalOpen] = useState(false);

  // Maintenance Log form
  const [clientId, setClientId] = useState('');
  const [monitorId, setMonitorId] = useState('');
  const [title, setTitle] = useState('');
  const [category, setCategory] = useState('SecurityPatch');
  const [description, setDescription] = useState('');
  const [workPerformed, setWorkPerformed] = useState('');
  const [timeSpent, setTimeSpent] = useState(30);
  const [visibleToClient, setVisibleToClient] = useState(true);

  // Maintenance Window form
  const [winTitle, setWinTitle] = useState('');
  const [winDesc, setWinDesc] = useState('');
  const [winHours, setWinHours] = useState(2);

  const load = useCallback(async () => {
    try {
      const [lData, wData, cData, mData] = await Promise.all([
        apiRequest<MaintenanceLogItem[]>('/api/v1/maintenance-logs'),
        apiRequest<MaintenanceWindowItem[]>('/api/v1/maintenance-windows'),
        apiRequest<ClientSummary[]>('/api/v1/clients'),
        apiRequest<MonitorSummary[]>('/api/v1/monitors'),
      ]);
      setLogs(lData);
      setWindows(wData);
      setClients(cData);
      setMonitors(mData);
      if (!clientId && cData.length > 0) setClientId(cData[0].id);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load maintenance data.');
    }
  }, [clientId, pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const handleCreateLog = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await apiRequest('/api/v1/maintenance-logs', {
        method: 'POST',
        body: JSON.stringify({
          clientId,
          monitorId: monitorId || null,
          title,
          category,
          description,
          status: workPerformed.trim() ? 'Completed' : 'Planned',
          workPerformed: workPerformed.trim() || null,
          timeSpentMinutes: timeSpent,
          visibleToClient,
        }),
      });
      setTitle('');
      setDescription('');
      setWorkPerformed('');
      setLogModalOpen(false);
      pushToast('emerald', 'Maintenance Logged', 'Recorded in client maintenance history.');
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to save log.');
    }
  };

  const handleCompleteLog = async (log: MaintenanceLogItem) => {
    const summary = window.prompt('Describe the work performed:', log.description);
    if (!summary) return;
    try {
      await apiRequest(`/api/v1/maintenance-logs/${log.id}/complete`, {
        method: 'PATCH',
        body: JSON.stringify({ workPerformed: summary, timeSpentMinutes: log.timeSpentMinutes ?? 30 }),
      });
      pushToast('emerald', 'Completed', `${log.title} marked completed.`);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not complete log.');
    }
  };

  const handleDeleteLog = async (id: string) => {
    await apiRequest(`/api/v1/maintenance-logs/${id}`, { method: 'DELETE' });
    load();
  };

  const handleCreateWindow = async (e: React.FormEvent) => {
    e.preventDefault();
    const startsAtUtc = new Date().toISOString();
    const endsAtUtc = new Date(Date.now() + winHours * 3600 * 1000).toISOString();
    try {
      await apiRequest('/api/v1/maintenance-windows', {
        method: 'POST',
        body: JSON.stringify({
          title: winTitle,
          description: winDesc || null,
          startsAtUtc,
          endsAtUtc,
          clientId: clientId || null,
          monitorId: monitorId || null,
        }),
      });
      setWinTitle('');
      setWinDesc('');
      setWinModalOpen(false);
      pushToast('emerald', 'Window Scheduled', 'Incidents will be suppressed during this maintenance window.');
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to schedule window.');
    }
  };

  const handleCancelWindow = async (id: string) => {
    await apiRequest(`/api/v1/maintenance-windows/${id}`, { method: 'DELETE' });
    pushToast('amber', 'Cancelled', 'Maintenance window cancelled.');
    load();
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Client Maintenance & Planned Windows</h1>
          <p className="mt-1 text-sm text-slate-400">
            Track maintenance tasks visible on client portals/PDFs and suppress alerts during deployments.
          </p>
        </div>
        <div className="flex gap-2">
          <button onClick={() => setWinModalOpen(true)} className={btnSecondary}>
            <CalendarClock className="h-4 w-4" /> Schedule Window
          </button>
          <button onClick={() => setLogModalOpen(true)} className={btnPrimary}>
            <Plus className="h-4 w-4" /> Log Maintenance
          </button>
        </div>
      </div>

      {/* Tabs */}
      <div className="flex gap-2 border-b border-slate-800 pb-3">
        <button
          onClick={() => setTab('logs')}
          className={`rounded-xl px-4 py-2 text-sm font-medium cursor-pointer ${
            tab === 'logs' ? 'bg-indigo-500/15 text-indigo-300 ring-1 ring-indigo-500/30' : 'text-slate-400 hover:text-white'
          }`}
        >
          Maintenance Logs ({logs.length})
        </button>
        <button
          onClick={() => setTab('windows')}
          className={`rounded-xl px-4 py-2 text-sm font-medium cursor-pointer ${
            tab === 'windows' ? 'bg-indigo-500/15 text-indigo-300 ring-1 ring-indigo-500/30' : 'text-slate-400 hover:text-white'
          }`}
        >
          Planned Windows ({windows.length})
        </button>
      </div>

      {tab === 'logs' ? (
        logs.length === 0 ? (
          <Card className="p-12 text-center">
            <Wrench className="mx-auto h-10 w-10 text-slate-600" />
            <p className="mt-3 text-sm text-slate-400">
              No maintenance tasks logged yet. Log security patches, fixes, or SSL renewals to show value to clients.
            </p>
          </Card>
        ) : (
          <div className="space-y-3">
            {logs.map((l) => (
              <Card key={l.id} className="p-5">
                <div className="flex flex-wrap items-start justify-between gap-3">
                  <div>
                    <div className="flex flex-wrap items-center gap-2">
                      <StatusBadge status={l.status} />
                      <span className="rounded bg-slate-800 px-2 py-0.5 text-[11px] text-indigo-300">{l.category}</span>
                      <span className="font-semibold text-white">{l.title}</span>
                      {l.visibleToClient && (
                        <span className="rounded bg-emerald-500/10 px-2 py-0.5 text-[10px] text-emerald-300">Client Visible</span>
                      )}
                    </div>
                    <div className="mt-1 text-xs text-slate-400">
                      {l.clientName}{l.monitorName ? ` • ${l.monitorName}` : ''} • {new Date(l.performedAtUtc).toLocaleDateString()}
                      {l.timeSpentMinutes ? ` • ${l.timeSpentMinutes} min` : ''}
                    </div>
                    <p className="mt-2 text-sm text-slate-300">{l.workPerformed || l.description}</p>
                  </div>
                  <div className="flex items-center gap-2">
                    {l.status !== 'Completed' && (
                      <button onClick={() => handleCompleteLog(l)} className={`${btnSecondary} text-xs`}>
                        <CheckCircle2 className="h-3.5 w-3.5 text-emerald-400" /> Complete
                      </button>
                    )}
                    <button onClick={() => handleDeleteLog(l.id)} className="rounded-lg p-1.5 text-slate-500 hover:bg-rose-500/10 hover:text-rose-400 cursor-pointer">
                      <Trash2 className="h-4 w-4" />
                    </button>
                  </div>
                </div>
              </Card>
            ))}
          </div>
        )
      ) : (
        <div className="space-y-3">
          {windows.length === 0 ? (
            <Card className="p-12 text-center text-sm text-slate-400">
              No planned maintenance windows scheduled.
            </Card>
          ) : (
            windows.map((w) => (
              <Card key={w.id} className="flex flex-wrap items-center justify-between gap-3 p-5">
                <div>
                  <div className="flex items-center gap-2">
                    <StatusBadge status={w.isCancelled ? 'Paused' : w.isCurrentlyActive ? 'InProgress' : 'Planned'} />
                    <span className="rounded bg-slate-800 px-2 py-0.5 text-[11px] text-slate-300">{w.scope}</span>
                    <span className="font-semibold text-white">{w.title}</span>
                  </div>
                  <div className="mt-1 text-xs text-slate-400">
                    {new Date(w.startsAtUtc).toLocaleString()} &rarr; {new Date(w.endsAtUtc).toLocaleString()}
                  </div>
                </div>
                {!w.isCancelled && (
                  <button onClick={() => handleCancelWindow(w.id)} className={`${btnSecondary} text-xs`}>
                    Cancel Window
                  </button>
                )}
              </Card>
            ))
          )}
        </div>
      )}

      {/* Log Maintenance Modal */}
      <Modal open={logModalOpen} onClose={() => setLogModalOpen(false)} title="Log Client Maintenance Activity">
        <form onSubmit={handleCreateLog} className="space-y-4">
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Client</label>
              <select className={inputClass} value={clientId} onChange={(e) => setClientId(e.target.value)} required>
                {clients.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
              </select>
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Category</label>
              <select className={inputClass} value={category} onChange={(e) => setCategory(e.target.value)}>
                <option value="SecurityPatch">Security Patch</option>
                <option value="BugFix">Bug Fix</option>
                <option value="DependencyUpdate">Dependency Update</option>
                <option value="PerformanceTuning">Performance Tuning</option>
                <option value="Infrastructure">Infrastructure</option>
                <option value="SslRenewal">SSL Renewal</option>
                <option value="Other">Other</option>
              </select>
            </div>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Task Title</label>
            <input className={inputClass} value={title} onChange={(e) => setTitle(e.target.value)} required placeholder="Upgrade PostgreSQL & apply TLS patches" />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Description</label>
            <textarea rows={2} className={inputClass} value={description} onChange={(e) => setDescription(e.target.value)} required />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Work Performed (leave empty to keep Planned)</label>
            <textarea rows={2} className={inputClass} value={workPerformed} onChange={(e) => setWorkPerformed(e.target.value)} />
          </div>
          <div className="flex items-center justify-between gap-3">
            <div className="w-36">
              <label className="mb-1 block text-xs text-slate-300">Time (minutes)</label>
              <input type="number" min={0} className={inputClass} value={timeSpent} onChange={(e) => setTimeSpent(Number(e.target.value))} />
            </div>
            <label className="flex items-center gap-2 pt-5 text-xs text-slate-300 cursor-pointer">
              <input type="checkbox" checked={visibleToClient} onChange={(e) => setVisibleToClient(e.target.checked)} />
              Show on Client Portal & PDF Report
            </label>
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setLogModalOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" className={btnPrimary}>Save Maintenance Log</button>
          </div>
        </form>
      </Modal>

      {/* Schedule Window Modal */}
      <Modal open={winModalOpen} onClose={() => setWinModalOpen(false)} title="Schedule Maintenance Window (Starts Now)">
        <form onSubmit={handleCreateWindow} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Window Title</label>
            <input className={inputClass} value={winTitle} onChange={(e) => setWinTitle(e.target.value)} required placeholder="Server Migration Window" />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Scope Monitor (optional)</label>
              <select className={inputClass} value={monitorId} onChange={(e) => setMonitorId(e.target.value)}>
                <option value="">All monitors in scope</option>
                {monitors.map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}
              </select>
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Duration (Hours)</label>
              <input type="number" min={1} max={72} className={inputClass} value={winHours} onChange={(e) => setWinHours(Number(e.target.value))} />
            </div>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Notes</label>
            <input className={inputClass} value={winDesc} onChange={(e) => setWinDesc(e.target.value)} placeholder="Suppressing false-alarm alerts during upgrade" />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setWinModalOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" className={btnPrimary}>Start Window</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
