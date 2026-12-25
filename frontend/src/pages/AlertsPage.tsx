import React, { useCallback, useEffect, useState } from 'react';
import { Bell, Plus, Send, Trash2 } from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { AlertChannelItem, AlertDeliveryLogItem } from '../types/api';
import { btnPrimary, btnSecondary, Card, formatRelativeTime, inputClass, Modal, StatusBadge } from '../components/UiPrimitives';

export function AlertsPage() {
  const { pushToast } = useRealtime();
  const [channels, setChannels] = useState<AlertChannelItem[]>([]);
  const [deliveries, setDeliveries] = useState<AlertDeliveryLogItem[]>([]);
  const [open, setOpen] = useState(false);

  const [name, setName] = useState('');
  const [channelType, setChannelType] = useState<'Email' | 'Discord' | 'Slack' | 'Webhook'>('Discord');
  const [target, setTarget] = useState('');
  const [signingSecret, setSigningSecret] = useState('');
  const [testingId, setTestingId] = useState<string | null>(null);

  const load = useCallback(async () => {
    try {
      const [cData, dData] = await Promise.all([
        apiRequest<AlertChannelItem[]>('/api/v1/alert-channels'),
        apiRequest<AlertDeliveryLogItem[]>('/api/v1/alert-channels/deliveries?take=30'),
      ]);
      setChannels(cData);
      setDeliveries(dData);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load alert channels.');
    }
  }, [pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await apiRequest('/api/v1/alert-channels', {
        method: 'POST',
        body: JSON.stringify({
          name,
          channelType,
          target,
          signingSecret: channelType === 'Webhook' && signingSecret ? signingSecret : null,
          notifyOnDown: true,
          notifyOnRecovery: true,
          notifyOnSslExpiry: true,
        }),
      });
      setName('');
      setTarget('');
      setSigningSecret('');
      setOpen(false);
      pushToast('emerald', 'Channel Added', `${name} (${channelType}) is now active.`);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to add channel.');
    }
  };

  const handleTest = async (ch: AlertChannelItem) => {
    setTestingId(ch.id);
    try {
      const res = await apiRequest<{ isSuccess: boolean; errorMessage?: string }>(
        `/api/v1/alert-channels/${ch.id}/test`,
        { method: 'POST' }
      );
      if (res.isSuccess) {
        pushToast('emerald', 'Test Alert Sent', res.errorMessage || `Delivered to ${ch.name}.`);
      } else {
        pushToast('rose', 'Delivery Failed', res.errorMessage || 'Endpoint rejected the alert.');
      }
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to send test alert.');
    } finally {
      setTestingId(null);
    }
  };

  const handleDelete = async (id: string) => {
    await apiRequest(`/api/v1/alert-channels/${id}`, { method: 'DELETE' });
    load();
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Alert Channels & Delivery Audit</h1>
          <p className="mt-1 text-sm text-slate-400">
            Email, Discord, Slack, and HMAC-SHA256 webhooks with Polly exponential backoff retries.
          </p>
        </div>
        <button onClick={() => setOpen(true)} className={btnPrimary}>
          <Plus className="h-4 w-4" /> Add Alert Channel
        </button>
      </div>

      {channels.length === 0 ? (
        <Card className="p-12 text-center">
          <Bell className="mx-auto h-10 w-10 text-slate-600" />
          <p className="mt-3 text-sm text-slate-400">
            No alert channels configured. Add Email, Discord, Slack, or a Custom Webhook to receive instant outage alerts.
          </p>
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {channels.map((ch) => (
            <Card key={ch.id} className="p-5">
              <div className="flex items-start justify-between gap-2">
                <div>
                  <div className="flex items-center gap-2">
                    <span className="rounded bg-indigo-500/15 px-2 py-0.5 text-xs font-semibold text-indigo-300">
                      {ch.channelType}
                    </span>
                    <span className="font-semibold text-white">{ch.name}</span>
                  </div>
                  <div className="mt-1.5 max-w-sm truncate font-mono text-xs text-slate-400">{ch.target}</div>
                </div>
                <div className="flex gap-1.5">
                  <button
                    disabled={testingId === ch.id}
                    onClick={() => handleTest(ch)}
                    className={`${btnSecondary} text-xs`}
                  >
                    <Send className="h-3.5 w-3.5" /> {testingId === ch.id ? 'Sending...' : 'Test'}
                  </button>
                  <button onClick={() => handleDelete(ch.id)} className="rounded-lg p-1.5 text-slate-500 hover:bg-rose-500/10 hover:text-rose-400 cursor-pointer">
                    <Trash2 className="h-4 w-4" />
                  </button>
                </div>
              </div>
              <div className="mt-3 flex flex-wrap gap-2 text-[11px] text-slate-400">
                {ch.notifyOnDown && <span className="rounded bg-slate-800 px-2 py-0.5">On Down</span>}
                {ch.notifyOnRecovery && <span className="rounded bg-slate-800 px-2 py-0.5">On Recovery</span>}
                {ch.notifyOnSslExpiry && <span className="rounded bg-slate-800 px-2 py-0.5">On SSL Expiry</span>}
                {ch.hasSigningSecret && <span className="rounded bg-emerald-500/15 px-2 py-0.5 text-emerald-300">HMAC Signed</span>}
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Delivery Logs */}
      <Card className="p-5">
        <h2 className="mb-4 text-sm font-semibold text-white">Recent Alert Deliveries</h2>
        {deliveries.length === 0 ? (
          <div className="text-sm text-slate-400">No alerts dispatched yet.</div>
        ) : (
          <div className="overflow-x-auto">
            <table className="w-full text-left text-xs">
              <thead className="border-b border-slate-800 text-slate-400">
                <tr>
                  <th className="pb-2.5">Channel</th>
                  <th className="pb-2.5">Event</th>
                  <th className="pb-2.5">Result</th>
                  <th className="pb-2.5">Attempts</th>
                  <th className="pb-2.5">Detail</th>
                  <th className="pb-2.5 text-right">Sent</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-800/60">
                {deliveries.map((d) => (
                  <tr key={d.id}>
                    <td className="py-2.5 font-medium text-slate-200">{d.channelName} ({d.channelType})</td>
                    <td className="py-2.5 font-mono text-indigo-300">{d.eventType}</td>
                    <td className="py-2.5"><StatusBadge status={d.isSuccess ? 'Healthy' : 'Critical'} /></td>
                    <td className="py-2.5 font-mono text-slate-300">{d.attemptCount}</td>
                    <td className="max-w-xs truncate py-2.5 text-slate-400">{d.errorMessage || `HTTP ${d.httpStatusCode ?? 200}`}</td>
                    <td className="py-2.5 text-right text-slate-500">{formatRelativeTime(d.sentAtUtc)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        )}
      </Card>

      <Modal open={open} onClose={() => setOpen(false)} title="Add Alert Channel">
        <form onSubmit={handleCreate} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Channel Name</label>
            <input className={inputClass} value={name} onChange={(e) => setName(e.target.value)} required placeholder="Engineering Discord" />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Channel Type</label>
            <select className={inputClass} value={channelType} onChange={(e) => setChannelType(e.target.value as 'Email' | 'Discord' | 'Slack' | 'Webhook')}>
              <option value="Discord">Discord Webhook</option>
              <option value="Slack">Slack Webhook</option>
              <option value="Email">Email (SMTP / Dev Log)</option>
              <option value="Webhook">Custom Webhook (HMAC-SHA256)</option>
            </select>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">
              {channelType === 'Email' ? 'Recipient Email' : 'Webhook URL'}
            </label>
            <input
              className={inputClass}
              value={target}
              onChange={(e) => setTarget(e.target.value)}
              required
              placeholder={channelType === 'Email' ? 'ops@agency.dev' : 'https://discord.com/api/webhooks/...'}
            />
          </div>
          {channelType === 'Webhook' && (
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">HMAC Signing Secret (optional)</label>
              <input className={inputClass} value={signingSecret} onChange={(e) => setSigningSecret(e.target.value)} placeholder="my-webhook-secret" />
            </div>
          )}
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" className={btnPrimary}>Create Channel</button>
          </div>
        </form>
      </Modal>
    </div>
  );
}
