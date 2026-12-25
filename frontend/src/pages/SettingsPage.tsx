import React, { useCallback, useEffect, useState } from 'react';
import { Copy, CreditCard, Key, Plus, Trash2 } from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { ApiKeyItem, PlanLimitInfo, WorkspaceBillingUsage } from '../types/api';
import { btnPrimary, btnSecondary, Card, formatRelativeTime, inputClass, Modal } from '../components/UiPrimitives';

export function SettingsPage() {
  const { pushToast } = useRealtime();
  const [usage, setUsage] = useState<WorkspaceBillingUsage | null>(null);
  const [plans, setPlans] = useState<PlanLimitInfo[]>([]);
  const [keys, setKeys] = useState<ApiKeyItem[]>([]);

  const [keyModalOpen, setKeyModalOpen] = useState(false);
  const [keyName, setKeyName] = useState('');
  const [createdPlaintext, setCreatedPlaintext] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const [uData, pData, kData] = await Promise.all([
        apiRequest<WorkspaceBillingUsage>('/api/v1/billing/usage'),
        apiRequest<PlanLimitInfo[]>('/api/v1/billing/plans', { skipAuth: true }),
        apiRequest<ApiKeyItem[]>('/api/v1/api-keys'),
      ]);
      setUsage(uData);
      setPlans(pData);
      setKeys(kData);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load settings.');
    }
  }, [pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const handleChangePlan = async (targetPlan: PlanLimitInfo['plan']) => {
    try {
      await apiRequest('/api/v1/billing/plan', {
        method: 'POST',
        body: JSON.stringify({ targetPlan }),
      });
      pushToast('emerald', 'Plan Updated', `Workspace switched to ${targetPlan} tier.`);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not change plan.');
    }
  };

  const handleCreateKey = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      const res = await apiRequest<{ key: ApiKeyItem; plaintextKey: string }>('/api/v1/api-keys', {
        method: 'POST',
        body: JSON.stringify({ name: keyName, scopes: 'read,write,deployments', expiresInDays: 90 }),
      });
      setCreatedPlaintext(res.plaintextKey);
      setKeyName('');
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not create API key.');
    }
  };

  const handleRevokeKey = async (id: string) => {
    await apiRequest(`/api/v1/api-keys/${id}`, { method: 'DELETE' });
    pushToast('amber', 'Revoked', 'API key revoked immediately.');
    load();
  };

  const quotaBars = usage
    ? [
        { label: 'Clients', q: usage.clients },
        { label: 'Monitors', q: usage.monitors },
        { label: 'Alert Channels', q: usage.alertChannels },
        { label: 'Status Pages', q: usage.statusPages },
        { label: 'API Keys', q: usage.apiKeys },
      ]
    : [];

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-2xl font-bold text-white">Subscription Plans & Programmatic API Keys</h1>
        <p className="mt-1 text-sm text-slate-400">
          Live SaaS quota tracking across workspace resources and SHA-256 hashed API keys for CI/CD integrations.
        </p>
      </div>

      {/* Quota Utilization */}
      {usage && (
        <Card className="p-5">
          <div className="mb-4 flex flex-wrap items-center justify-between gap-2">
            <div className="flex items-center gap-2">
              <CreditCard className="h-4 w-4 text-indigo-400" />
              <h2 className="text-sm font-semibold text-white">
                Current Plan: <span className="text-indigo-300">{usage.planDisplayName}</span> (${usage.monthlyPriceUsd}/mo)
              </h2>
            </div>
            <span className="text-xs text-slate-400">
              Min Interval: {usage.minCheckIntervalSeconds}s • Retention: {usage.dataRetentionDays}d
            </span>
          </div>

          <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-5">
            {quotaBars.map(({ label, q }) => {
              const pct = Math.min(100, q.limit === 0 ? 0 : Math.round((q.used / q.limit) * 100));
              return (
                <div key={label} className="rounded-xl border border-slate-800 bg-[#090D16] p-3.5">
                  <div className="flex items-center justify-between text-xs">
                    <span className="text-slate-400">{label}</span>
                    <span className="font-mono font-semibold text-white">{q.used}/{q.limit}</span>
                  </div>
                  <div className="mt-2 h-1.5 w-full overflow-hidden rounded-full bg-slate-800">
                    <div
                      className={`h-full rounded-full ${pct >= 90 ? 'bg-rose-500' : 'bg-indigo-500'}`}
                      style={{ width: `${pct}%` }}
                    />
                  </div>
                </div>
              );
            })}
          </div>
        </Card>
      )}

      {/* Plan Catalog */}
      <div className="grid gap-4 md:grid-cols-3">
        {plans.map((p) => {
          const isCurrent = usage?.plan === p.plan;
          return (
            <Card
              key={p.plan}
              className={`flex flex-col justify-between p-5 ${isCurrent ? 'border-indigo-500/60 ring-1 ring-indigo-500/30' : ''}`}
            >
              <div>
                <div className="flex items-center justify-between">
                  <h3 className="text-base font-semibold text-white">{p.displayName}</h3>
                  {isCurrent && (
                    <span className="rounded-full bg-indigo-500/20 px-2.5 py-0.5 text-[11px] font-medium text-indigo-300">
                      Active
                    </span>
                  )}
                </div>
                <div className="mt-2 text-3xl font-bold text-white">
                  ${p.monthlyPriceUsd}
                  <span className="text-xs font-normal text-slate-400">/month</span>
                </div>
                <ul className="mt-4 space-y-1.5 text-xs text-slate-300">
                  <li>• Up to {p.maxClients} agency clients</li>
                  <li>• Up to {p.maxMonitors} monitors ({p.minIntervalSeconds}s min interval)</li>
                  <li>• {p.maxAlertChannels} alert channels & {p.maxStatusPages} status pages</li>
                  <li>• {p.maxApiKeys} API keys • {p.dataRetentionDays}-day retention</li>
                </ul>
              </div>
              <button
                disabled={isCurrent}
                onClick={() => handleChangePlan(p.plan)}
                className={`${isCurrent ? btnSecondary : btnPrimary} mt-5 w-full`}
              >
                {isCurrent ? 'Current Plan' : `Switch to ${p.plan}`}
              </button>
            </Card>
          );
        })}
      </div>

      {/* API Keys */}
      <Card className="p-5">
        <div className="mb-4 flex items-center justify-between">
          <div className="flex items-center gap-2">
            <Key className="h-4 w-4 text-cyan-400" />
            <h2 className="text-sm font-semibold text-white">Programmatic API Keys (X-Api-Key)</h2>
          </div>
          <button
            onClick={() => {
              setCreatedPlaintext(null);
              setKeyModalOpen(true);
            }}
            className={btnPrimary}
          >
            <Plus className="h-4 w-4" /> Generate Key
          </button>
        </div>

        {keys.length === 0 ? (
          <div className="text-sm text-slate-400">No API keys created yet.</div>
        ) : (
          <div className="space-y-2.5">
            {keys.map((k) => (
              <div key={k.id} className="flex flex-wrap items-center justify-between gap-2 rounded-xl border border-slate-800 bg-[#090D16] p-3.5">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="font-semibold text-white">{k.name}</span>
                    <span className="rounded bg-slate-800 px-2 py-0.5 font-mono text-xs text-cyan-300">{k.keyPrefix}...</span>
                    {k.isRevoked && <span className="rounded bg-rose-500/15 px-2 py-0.5 text-[10px] text-rose-300">Revoked</span>}
                  </div>
                  <div className="mt-1 text-xs text-slate-500">
                    Scopes: {k.scopes} • Last used: {formatRelativeTime(k.lastUsedAtUtc)}
                  </div>
                </div>
                {!k.isRevoked && (
                  <button onClick={() => handleRevokeKey(k.id)} className="rounded-lg p-1.5 text-slate-500 hover:bg-rose-500/10 hover:text-rose-400 cursor-pointer">
                    <Trash2 className="h-4 w-4" />
                  </button>
                )}
              </div>
            ))}
          </div>
        )}
      </Card>

      <Modal open={keyModalOpen} onClose={() => setKeyModalOpen(false)} title="Generate Programmatic API Key">
        {createdPlaintext ? (
          <div className="space-y-4">
            <div className="rounded-xl border border-amber-500/30 bg-amber-500/10 p-3 text-xs text-amber-200">
              Copy this key now—it is SHA-256 hashed in PostgreSQL and will never be shown again.
            </div>
            <div className="rounded-xl border border-slate-800 bg-[#090D16] p-3 font-mono text-xs break-all text-emerald-300">
              {createdPlaintext}
            </div>
            <div className="flex justify-end gap-2">
              <button
                onClick={() => {
                  navigator.clipboard.writeText(createdPlaintext);
                  pushToast('emerald', 'Copied', 'API key copied to clipboard.');
                }}
                className={btnPrimary}
              >
                <Copy className="h-4 w-4" /> Copy Key
              </button>
              <button onClick={() => setKeyModalOpen(false)} className={btnSecondary}>Done</button>
            </div>
          </div>
        ) : (
          <form onSubmit={handleCreateKey} className="space-y-4">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Key Name</label>
              <input className={inputClass} value={keyName} onChange={(e) => setKeyName(e.target.value)} required placeholder="GitHub Actions CI" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setKeyModalOpen(false)} className={btnSecondary}>Cancel</button>
              <button type="submit" className={btnPrimary}>Create Key</button>
            </div>
          </form>
        )}
      </Modal>
    </div>
  );
}
