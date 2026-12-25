import React, { useCallback, useEffect, useState } from 'react';
import { Copy, ExternalLink, Globe, ListChecks, Plus, Trash2 } from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { MonitorSummary, StatusPageSummary } from '../types/api';
import { btnPrimary, btnSecondary, Card, inputClass, Modal } from '../components/UiPrimitives';

export function StatusPagesPage() {
  const { pushToast } = useRealtime();
  const [pages, setPages] = useState<StatusPageSummary[]>([]);
  const [monitors, setMonitors] = useState<MonitorSummary[]>([]);
  const [createOpen, setCreateOpen] = useState(false);

  const [title, setTitle] = useState('');
  const [slug, setSlug] = useState('');
  const [description, setDescription] = useState('');
  const [brandColorHex, setBrandColorHex] = useState('#6366F1');
  const [isPublic, setIsPublic] = useState(true);

  const [assignPage, setAssignPage] = useState<StatusPageSummary | null>(null);
  const [selectedMonitorIds, setSelectedMonitorIds] = useState<string[]>([]);

  const load = useCallback(async () => {
    try {
      const [pData, mData] = await Promise.all([
        apiRequest<StatusPageSummary[]>('/api/v1/status-pages'),
        apiRequest<MonitorSummary[]>('/api/v1/monitors'),
      ]);
      setPages(pData);
      setMonitors(mData);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load status pages.');
    }
  }, [pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    try {
      await apiRequest('/api/v1/status-pages', {
        method: 'POST',
        body: JSON.stringify({
          title,
          slug: slug || title,
          description: description || null,
          brandColorHex,
          isPublic,
        }),
      });
      setTitle('');
      setSlug('');
      setDescription('');
      setCreateOpen(false);
      pushToast('emerald', 'Status Page Created', 'Now assign monitors to display on your page.');
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to create status page.');
    }
  };

  const handleSaveMonitors = async () => {
    if (!assignPage) return;
    try {
      await apiRequest(`/api/v1/status-pages/${assignPage.id}/monitors`, {
        method: 'PUT',
        body: JSON.stringify({ monitorIds: selectedMonitorIds }),
      });
      setAssignPage(null);
      pushToast('emerald', 'Updated', 'Status page monitors saved.');
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to assign monitors.');
    }
  };

  const handleDelete = async (id: string) => {
    await apiRequest(`/api/v1/status-pages/${id}`, { method: 'DELETE' });
    load();
  };

  const buildPublicUrl = (p: StatusPageSummary) =>
    `${window.location.origin}/status/${p.slug}${!p.isPublic && p.accessToken ? `?token=${p.accessToken}` : ''}`;

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Branded Public & Private Status Pages</h1>
          <p className="mt-1 text-sm text-slate-400">
            Share live uptime bars, active incidents, and scheduled maintenance with clients & users.
          </p>
        </div>
        <button onClick={() => setCreateOpen(true)} className={btnPrimary}>
          <Plus className="h-4 w-4" /> Create Status Page
        </button>
      </div>

      {pages.length === 0 ? (
        <Card className="p-12 text-center">
          <Globe className="mx-auto h-10 w-10 text-slate-600" />
          <p className="mt-3 text-sm text-slate-400">No status pages yet. Create a public or private branded status page.</p>
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {pages.map((p) => {
            const url = buildPublicUrl(p);
            return (
              <Card key={p.id} className="p-5">
                <div className="flex items-start justify-between gap-2">
                  <div className="flex items-center gap-3">
                    <span className="h-4 w-4 rounded-full" style={{ backgroundColor: p.brandColorHex }} />
                    <div>
                      <h3 className="font-semibold text-white">{p.title}</h3>
                      <div className="text-xs text-slate-400">
                        /status/{p.slug} • {p.isPublic ? 'Public' : 'Private Token'} • {p.monitorCount} monitor(s)
                      </div>
                    </div>
                  </div>
                  <button onClick={() => handleDelete(p.id)} className="rounded-lg p-1.5 text-slate-500 hover:bg-rose-500/10 hover:text-rose-400 cursor-pointer">
                    <Trash2 className="h-4 w-4" />
                  </button>
                </div>

                {p.description && <p className="mt-2 text-xs text-slate-400">{p.description}</p>}

                <div className="mt-4 flex flex-wrap gap-2 border-t border-slate-800/80 pt-4">
                  <button
                    onClick={() => {
                      setAssignPage(p);
                      setSelectedMonitorIds(monitors.map((m) => m.id));
                    }}
                    className={`${btnSecondary} text-xs`}
                  >
                    <ListChecks className="h-3.5 w-3.5" /> Assign Monitors
                  </button>
                  <button
                    onClick={() => {
                      navigator.clipboard.writeText(url);
                      pushToast('emerald', 'Copied', 'Status page URL copied.');
                    }}
                    className={`${btnSecondary} text-xs`}
                  >
                    <Copy className="h-3.5 w-3.5" /> Copy Link
                  </button>
                  <a href={url} target="_blank" rel="noreferrer" className={`${btnPrimary} text-xs py-2`}>
                    <ExternalLink className="h-3.5 w-3.5" /> Open Live Page
                  </a>
                </div>
              </Card>
            );
          })}
        </div>
      )}

      <Modal open={createOpen} onClose={() => setCreateOpen(false)} title="Create Branded Status Page">
        <form onSubmit={handleCreate} className="space-y-4">
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Page Title</label>
            <input className={inputClass} value={title} onChange={(e) => setTitle(e.target.value)} required placeholder="PulseCraft Systems Status" />
          </div>
          <div className="grid grid-cols-2 gap-3">
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">URL Slug</label>
              <input className={inputClass} value={slug} onChange={(e) => setSlug(e.target.value)} required placeholder="pulsecraft-status" />
            </div>
            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Brand Color</label>
              <input type="color" className="h-10 w-full rounded-xl border border-slate-700 bg-[#090D16] p-1" value={brandColorHex} onChange={(e) => setBrandColorHex(e.target.value)} />
            </div>
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Description</label>
            <input className={inputClass} value={description} onChange={(e) => setDescription(e.target.value)} placeholder="Real-time status for all managed client apps." />
          </div>
          <label className="flex items-center gap-2 text-xs text-slate-300 cursor-pointer">
            <input type="checkbox" checked={isPublic} onChange={(e) => setIsPublic(e.target.checked)} />
            Publicly accessible (uncheck to require a private access token)
          </label>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setCreateOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" className={btnPrimary}>Create Status Page</button>
          </div>
        </form>
      </Modal>

      <Modal open={!!assignPage} onClose={() => setAssignPage(null)} title={`Assign Monitors — ${assignPage?.title}`}>
        <div className="space-y-3">
          {monitors.length === 0 ? (
            <div className="text-sm text-slate-400">No monitors available yet.</div>
          ) : (
            monitors.map((m) => {
              const checked = selectedMonitorIds.includes(m.id);
              return (
                <label key={m.id} className="flex items-center justify-between rounded-xl border border-slate-800 bg-[#090D16] p-3 cursor-pointer">
                  <div>
                    <div className="text-sm font-medium text-white">{m.name}</div>
                    <div className="text-xs text-slate-400">{m.clientName} • {m.url}</div>
                  </div>
                  <input
                    type="checkbox"
                    checked={checked}
                    onChange={() =>
                      setSelectedMonitorIds((prev) =>
                        checked ? prev.filter((id) => id !== m.id) : [...prev, m.id]
                      )
                    }
                  />
                </label>
              );
            })
          )}
          <div className="flex justify-end gap-2 pt-3">
            <button onClick={() => setAssignPage(null)} className={btnSecondary}>Cancel</button>
            <button onClick={handleSaveMonitors} className={btnPrimary}>Save Monitors</button>
          </div>
        </div>
      </Modal>
    </div>
  );
}
