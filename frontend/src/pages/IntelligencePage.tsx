import React, { useCallback, useEffect, useState } from 'react';
import { GitBranch, Plus, ShieldCheck, Sparkles } from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type {
  DeploymentEventItem,
  MaintenanceRecommendation,
  MonitorSummary,
  WorkspaceSlaOverview,
} from '../types/api';
import {
  btnPrimary,
  btnSecondary,
  Card,
  formatDuration,
  formatRelativeTime,
  inputClass,
  Modal,
  StatusBadge,
} from '../components/UiPrimitives';

export function IntelligencePage() {
  const { pushToast } = useRealtime();
  const [sla, setSla] = useState<WorkspaceSlaOverview | null>(null);
  const [recs, setRecs] = useState<MaintenanceRecommendation[]>([]);
  const [deployments, setDeployments] = useState<DeploymentEventItem[]>([]);
  const [monitors, setMonitors] = useState<MonitorSummary[]>([]);

  const [deployOpen, setDeployOpen] = useState(false);
  const [monitorId, setMonitorId] = useState('');
  const [repoName, setRepoName] = useState('laibamunir-dev/client-app');
  const [commitSha, setCommitSha] = useState('a1b2c3d4e5f6');
  const [commitMsg, setCommitMsg] = useState('');
  const [env, setEnv] = useState('production');

  const load = useCallback(async () => {
    try {
      const [sData, rData, dData, mData] = await Promise.all([
        apiRequest<WorkspaceSlaOverview>('/api/v1/intelligence/sla?days=30'),
        apiRequest<MaintenanceRecommendation[]>('/api/v1/intelligence/recommendations?days=30'),
        apiRequest<DeploymentEventItem[]>('/api/v1/deployments?take=20'),
        apiRequest<MonitorSummary[]>('/api/v1/monitors'),
      ]);
      setSla(sData);
      setRecs(rData);
      setDeployments(dData);
      setMonitors(mData);
      if (!monitorId && mData.length > 0) setMonitorId(mData[0].id);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load intelligence data.');
    }
  }, [monitorId, pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const handleRecordDeploy = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await apiRequest('/api/v1/deployments', {
        method: 'POST',
        body: JSON.stringify({
          monitorId,
          repositoryFullName: repoName,
          commitSha,
          environment: env,
          commitMessage: commitMsg || null,
          branch: 'main',
        }),
      });
      setDeployOpen(false);
      setCommitMsg('');
      pushToast('emerald', 'Deployment Logged', 'Any outage within 45 min will now auto-correlate with this deploy.');
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not record deployment.');
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Deployment Intelligence & SLA Compliance</h1>
          <p className="mt-1 text-sm text-slate-400">
            GitHub deployment correlation, 30-day SLA error budgets, and proactive maintenance recommendations.
          </p>
        </div>
        <button onClick={() => setDeployOpen(true)} className={btnPrimary}>
          <Plus className="h-4 w-4" /> Record Deployment
        </button>
      </div>

      {/* Recommendations */}
      <Card className="p-5">
        <div className="mb-4 flex items-center gap-2">
          <Sparkles className="h-4 w-4 text-indigo-400" />
          <h2 className="text-sm font-semibold text-white">Proactive Maintenance Recommendations</h2>
        </div>
        {recs.length === 0 ? (
          <div className="flex items-center gap-2.5 rounded-xl border border-emerald-500/20 bg-emerald-500/5 p-4 text-sm text-emerald-300">
            <ShieldCheck className="h-5 w-5" /> No recurring issues, SLA breaches, or SSL risks detected across your fleet.
          </div>
        ) : (
          <div className="grid gap-3 md:grid-cols-2">
            {recs.map((r, idx) => (
              <div key={`${r.monitorId}-${idx}`} className="rounded-xl border border-slate-800 bg-[#090D16] p-4">
                <div className="flex items-center justify-between gap-2">
                  <StatusBadge status={r.severity} />
                  <span className="text-[11px] text-slate-500">{r.clientName} • {r.monitorName}</span>
                </div>
                <div className="mt-2 text-sm font-semibold text-white">{r.title}</div>
                <p className="mt-1 text-xs text-slate-400">{r.evidence}</p>
                <p className="mt-2 text-xs text-indigo-300">{r.recommendedAction}</p>
              </div>
            ))}
          </div>
        )}
      </Card>

      {/* SLA Compliance Table */}
      <Card className="p-5">
        <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
          <h2 className="text-sm font-semibold text-white">30-Day SLA Error Budgets</h2>
          {sla && (
            <div className="text-xs text-slate-400">
              <span className="text-emerald-400 font-semibold">{sla.compliantCount} Compliant</span> •{' '}
              <span className="text-rose-400 font-semibold">{sla.breachedCount} Breached</span>
            </div>
          )}
        </div>
        {!sla || sla.monitors.length === 0 ? (
          <div className="text-sm text-slate-400">No monitors configured yet.</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-800 text-xs text-slate-400">
                <tr>
                  <th className="pb-2.5 font-medium">Monitor</th>
                  <th className="pb-2.5 font-medium">Target</th>
                  <th className="pb-2.5 font-medium">Actual</th>
                  <th className="pb-2.5 font-medium">Error Budget Remaining</th>
                  <th className="pb-2.5 text-right font-medium">Status</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/70">
                {sla.monitors.map((m) => (
                  <tr key={m.monitorId}>
                    <td className="py-3">
                      <div className="font-medium text-white">{m.monitorName}</div>
                      <div className="text-xs text-slate-500">{m.clientName}</div>
                    </td>
                    <td className="py-3 font-mono text-xs text-slate-300">{m.targetSlaPercent.toFixed(2)}%</td>
                    <td className="py-3 font-mono text-xs font-semibold text-white">{m.actualUptimePercent.toFixed(2)}%</td>
                    <td className="py-3 font-mono text-xs text-slate-300">
                      {formatDuration(m.remainingErrorBudgetSeconds)} / {formatDuration(m.allowedDowntimeSeconds)}
                    </td>
                    <td className="py-3 text-right">
                      <StatusBadge status={m.isCompliant ? 'Healthy' : 'Critical'} />
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      {/* Recent Deployments */}
      <Card className="p-5">
        <div className="mb-4 flex items-center gap-2">
          <GitBranch className="h-4 w-4 text-cyan-400" />
          <h2 className="text-sm font-semibold text-white">Recent Deployments (Correlation Window: 45 min)</h2>
        </div>
        {deployments.length === 0 ? (
          <div className="text-sm text-slate-400">No deployments recorded yet.</div>
        ) : (
          <div className="space-y-2.5">
            {deployments.map((d) => (
              <div key={d.id} className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-800 bg-[#090D16] p-3.5">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="rounded bg-indigo-500/15 px-2 py-0.5 font-mono text-xs text-indigo-300">{d.shortSha}</span>
                    <span className="text-sm font-medium text-white">{d.repositoryFullName}</span>
                    <span className="rounded bg-slate-800 px-2 py-0.5 text-[11px] text-slate-300">{d.environment}</span>
                  </div>
                  <div className="mt-1 text-xs text-slate-400">
                    Monitor: {d.monitorName} {d.commitMessage ? `• "${d.commitMessage}"` : ''}
                  </div>
                </div>
                <span className="text-xs text-slate-500">{formatRelativeTime(d.deployedAtUtc)}</span>
              </div>
            ))}
          </div>
        )}
      </Card>

      <Modal open={deployOpen} onClose={() => setDeployOpen(false)} title="Record CI/CD Deployment">
        <form onSubmit={handleRecordDeploy} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Monitor</label>
            <select className={inputClass} value={monitorId} onChange={(e) => setMonitorId(e.target.value)} required>
              {monitors.map((m) => <option key={m.id} value={m.id}>{m.name}</option>)}
            </select>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">GitHub Repository (owner/repo)</label>
            <input className={inputClass} value={repoName} onChange={(e) => setRepoName(e.target.value)} required />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Commit SHA</label>
              <input className={inputClass} value={commitSha} onChange={(e) => setCommitSha(e.target.value)} required />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Environment</label>
              <input className={inputClass} value={env} onChange={(e) => setEnv(e.target.value)} required />
            </div>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Commit Message</label>
            <input className={inputClass} value={commitMsg} onChange={(e) => setCommitMsg(e.target.value)} placeholder="Update checkout handler" />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setDeployOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" className={btnPrimary}>Record Deployment</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
