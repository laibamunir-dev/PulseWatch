import React, { useCallback, useEffect, useState } from 'react';
import { Lock, RefreshCw, ShieldAlert, ShieldCheck } from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { SslOverview } from '../types/api';
import { btnSecondary, Card, formatRelativeTime, StatusBadge } from '../components/UiPrimitives';

export function SslPage() {
  const { pushToast } = useRealtime();
  const [overview, setOverview] = useState<SslOverview | null>(null);
  const [loading, setLoading] = useState(true);
  const [inspectingId, setInspectingId] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const data = await apiRequest<SslOverview>('/api/v1/monitors/ssl-status');
      setOverview(data);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load SSL overview.');
    } finally {
      setLoading(false);
    }
  }, [pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const inspectNow = async (monitorId: string, name: string) => {
    setInspectingId(monitorId);
    try {
      await apiRequest(`/api/v1/monitors/${monitorId}/inspect-ssl`, { method: 'POST' });
      pushToast('emerald', 'TLS Inspected', `Refreshed certificate details for ${name}.`);
      load();
    } catch (err) {
      pushToast('rose', 'Inspection Error', err instanceof Error ? err.message : 'Failed.');
    } finally {
      setInspectingId(null);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">SSL / TLS Certificate Monitoring</h1>
          <p className="mt-1 text-sm text-slate-400">
            SSRF-safe TLS handshake inspector tracking certificate issuers, validity, and expiration risk.
          </p>
        </div>
        <button onClick={load} className={btnSecondary}>
          <RefreshCw className="h-4 w-4" /> Refresh
        </button>
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-4">
        <Card className="p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Healthy Certs</span>
            <ShieldCheck className="h-4 w-4 text-emerald-400" />
          </div>
          <div className="mt-2 text-2xl font-bold text-emerald-400">{overview?.healthyCount ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Expiring Soon (&le;30d)</span>
            <Lock className="h-4 w-4 text-amber-400" />
          </div>
          <div className="mt-2 text-2xl font-bold text-amber-400">{overview?.expiringSoonCount ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Critical (&le;7d)</span>
            <ShieldAlert className="h-4 w-4 text-rose-400" />
          </div>
          <div className="mt-2 text-2xl font-bold text-rose-400">{overview?.criticalCount ?? 0}</div>
        </Card>
        <Card className="p-4">
          <div className="flex items-center justify-between text-xs text-slate-400">
            <span>Expired / Invalid</span>
            <ShieldAlert className="h-4 w-4 text-rose-500" />
          </div>
          <div className="mt-2 text-2xl font-bold text-rose-500">
            {(overview?.expiredCount ?? 0) + (overview?.invalidCount ?? 0)}
          </div>
        </Card>
      </div>

      {loading ? (
        <div className="text-sm text-slate-400">Loading SSL certificates...</div>
      ) : !overview || overview.monitors.length === 0 ? (
        <Card className="p-12 text-center text-sm text-slate-400">
          Add an HTTPS monitor to automatically track its TLS certificate expiration.
        </Card>
      ) : (
        <Card className="overflow-hidden">
          <div className="overflow-x-auto">
            <table className="w-full text-left text-sm">
              <thead className="border-b border-slate-800 bg-slate-900/50 text-xs text-slate-400">
                <tr>
                  <th className="px-5 py-3.5 font-medium">Monitor</th>
                  <th className="px-4 py-3.5 font-medium">Status</th>
                  <th className="px-4 py-3.5 font-medium">Days Left</th>
                  <th className="px-4 py-3.5 font-medium">Issuer</th>
                  <th className="px-4 py-3.5 font-medium">Checked</th>
                  <th className="px-5 py-3.5 text-right font-medium">Action</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/70">
                {overview.monitors.map((m) => (
                  <tr key={m.monitorId} className="hover:bg-slate-800/30">
                    <td className="px-5 py-4">
                      <div className="font-semibold text-white">{m.monitorName}</div>
                      <div className="text-xs text-slate-400">{m.clientName} • {m.url}</div>
                    </td>
                    <td className="px-4 py-4">
                      <StatusBadge status={m.healthStatus} />
                    </td>
                    <td className="px-4 py-4 font-mono text-xs text-slate-200">
                      {m.daysRemaining !== null && m.daysRemaining !== undefined ? `${m.daysRemaining}d` : '—'}
                    </td>
                    <td className="max-w-xs truncate px-4 py-4 text-xs text-slate-400">
                      {m.error || m.issuer || 'Not inspected yet'}
                    </td>
                    <td className="px-4 py-4 text-xs text-slate-500">
                      {formatRelativeTime(m.lastCheckedAtUtc)}
                    </td>
                    <td className="px-5 py-4 text-right">
                      <button
                        disabled={inspectingId === m.monitorId}
                        onClick={() => inspectNow(m.monitorId, m.monitorName)}
                        className={`${btnSecondary} text-xs`}
                      >
                        {inspectingId === m.monitorId ? 'Inspecting...' : 'Inspect Now'}
                      </button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Card>
      )}
    </div>
  );
}
