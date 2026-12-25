import React, { useCallback, useEffect, useState } from 'react';
import {
  Building2,
  Copy,
  ExternalLink,
  FileDown,
  KeyRound,
  Plus,
  RefreshCw,
  ShieldOff,
  Trash2,
} from 'lucide-react';
import { apiRequest, downloadPdfFile } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { ClientPortalSettings, ClientSummary } from '../types/api';
import { btnPrimary, btnSecondary, Card, inputClass, Modal } from '../components/UiPrimitives';

export function ClientsPage() {
  const { pushToast } = useRealtime();
  const [clients, setClients] = useState<ClientSummary[]>([]);
  const [loading, setLoading] = useState(true);
  const [createOpen, setCreateOpen] = useState(false);

  const [name, setName] = useState('');
  const [contactEmail, setContactEmail] = useState('');
  const [companyUrl, setCompanyUrl] = useState('');
  const [notes, setNotes] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const [portalModal, setPortalModal] = useState<ClientPortalSettings | null>(null);

  const load = useCallback(async () => {
    try {
      const data = await apiRequest<ClientSummary[]>('/api/v1/clients');
      setClients(data);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load clients.');
    } finally {
      setLoading(false);
    }
  }, [pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setSubmitting(true);
    try {
      await apiRequest('/api/v1/clients', {
        method: 'POST',
        body: JSON.stringify({
          name,
          contactEmail,
          companyUrl: companyUrl || null,
          notes: notes || null,
        }),
      });
      setName('');
      setContactEmail('');
      setCompanyUrl('');
      setNotes('');
      setCreateOpen(false);
      pushToast('emerald', 'Client Added', `${name} has been added to your workspace.`);
      load();
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Failed to create client.');
    } finally {
      setSubmitting(false);
    }
  };

  const handleArchive = async (c: ClientSummary) => {
    if (!window.confirm(`Archive client "${c.name}"?`)) return;
    try {
      await apiRequest(`/api/v1/clients/${c.id}`, { method: 'DELETE' });
      pushToast('indigo', 'Client Archived', `${c.name} was archived.`);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to archive client.');
    }
  };

  const handleDownloadPdf = async (c: ClientSummary) => {
    try {
      pushToast('indigo', 'Generating PDF', `Building 30-day QuestPDF report for ${c.name}...`);
      await downloadPdfFile(
        `/api/v1/analytics/clients/${c.id}/report.pdf?days=30`,
        `pulsewatch-${c.name.toLowerCase().replace(/\s+/g, '-')}-30d.pdf`
      );
    } catch (err) {
      pushToast('rose', 'PDF Failed', err instanceof Error ? err.message : 'Could not download report.');
    }
  };

  const handleEnablePortal = async (c: ClientSummary) => {
    try {
      const settings = await apiRequest<ClientPortalSettings>(`/api/v1/clients/${c.id}/portal/enable`, {
        method: 'POST',
        body: JSON.stringify({}),
      });
      setPortalModal(settings);
    } catch (err) {
      pushToast('rose', 'Portal Error', err instanceof Error ? err.message : 'Could not enable portal.');
    }
  };

  const handleRotateToken = async () => {
    if (!portalModal) return;
    try {
      const settings = await apiRequest<ClientPortalSettings>(
        `/api/v1/clients/${portalModal.clientId}/portal/regenerate-token`,
        { method: 'POST' }
      );
      setPortalModal(settings);
      pushToast('emerald', 'Token Rotated', 'Old client portal link has been invalidated.');
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to rotate token.');
    }
  };

  const handleDisablePortal = async () => {
    if (!portalModal) return;
    try {
      await apiRequest(`/api/v1/clients/${portalModal.clientId}/portal/disable`, { method: 'POST' });
      setPortalModal(null);
      pushToast('amber', 'Portal Disabled', 'Client portal access has been revoked.');
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to disable portal.');
    }
  };

  const frontendPortalUrl = portalModal?.portalSlug
    ? `${window.location.origin}/portal/${portalModal.portalSlug}?token=${portalModal.portalAccessToken}`
    : '';

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Clients & Read-Only Portals</h1>
          <p className="mt-1 text-sm text-slate-400">
            Organize websites by agency client, export QuestPDF reports, and share tokenized portals.
          </p>
        </div>
        <button onClick={() => setCreateOpen(true)} className={btnPrimary}>
          <Plus className="h-4 w-4" />
          Add Client
        </button>
      </div>

      {loading ? (
        <div className="text-sm text-slate-400">Loading clients...</div>
      ) : clients.length === 0 ? (
        <Card className="p-12 text-center">
          <Building2 className="mx-auto h-10 w-10 text-slate-600" />
          <h3 className="mt-3 text-base font-semibold text-white">No clients yet</h3>
          <p className="mt-1 text-sm text-slate-400">
            Create your first client profile to attach websites, APIs, and maintenance logs.
          </p>
          <button onClick={() => setCreateOpen(true)} className={`${btnPrimary} mt-4`}>
            <Plus className="h-4 w-4" /> Create First Client
          </button>
        </Card>
      ) : (
        <div className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
          {clients.map((c) => (
            <Card key={c.id} className="flex flex-col justify-between p-5">
              <div>
                <div className="flex items-start justify-between gap-2">
                  <div>
                    <h3 className="text-base font-semibold text-white">{c.name}</h3>
                    <div className="text-xs text-slate-400">{c.contactEmail}</div>
                  </div>
                  <button
                    onClick={() => handleArchive(c)}
                    title="Archive client"
                    className="rounded-lg p-1.5 text-slate-500 hover:bg-rose-500/10 hover:text-rose-400 cursor-pointer"
                  >
                    <Trash2 className="h-4 w-4" />
                  </button>
                </div>

                {c.companyUrl && (
                  <a
                    href={c.companyUrl}
                    target="_blank"
                    rel="noreferrer"
                    className="mt-2 inline-flex items-center gap-1 text-xs text-indigo-400 hover:underline"
                  >
                    {c.companyUrl} <ExternalLink className="h-3 w-3" />
                  </a>
                )}

                {c.notes && <p className="mt-2 text-xs text-slate-400">{c.notes}</p>}

                <div className="mt-4 grid grid-cols-3 gap-2 rounded-xl bg-[#090D16] p-3 text-center">
                  <div>
                    <div className="text-lg font-bold text-white">{c.totalMonitors}</div>
                    <div className="text-[10px] text-slate-500">Total</div>
                  </div>
                  <div>
                    <div className="text-lg font-bold text-emerald-400">{c.upMonitors}</div>
                    <div className="text-[10px] text-slate-500">Up</div>
                  </div>
                  <div>
                    <div className="text-lg font-bold text-rose-400">{c.downMonitors}</div>
                    <div className="text-[10px] text-slate-500">Down</div>
                  </div>
                </div>
              </div>

              <div className="mt-4 flex flex-wrap gap-2 border-t border-slate-800/80 pt-4">
                <button onClick={() => handleEnablePortal(c)} className={`${btnSecondary} flex-1 text-xs`}>
                  <KeyRound className="h-3.5 w-3.5" />
                  Client Portal
                </button>
                <button onClick={() => handleDownloadPdf(c)} className={`${btnSecondary} flex-1 text-xs`}>
                  <FileDown className="h-3.5 w-3.5" />
                  PDF Report
                </button>
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Create Client Modal */}
      <Modal open={createOpen} onClose={() => setCreateOpen(false)} title="Add Agency Client">
        <form onSubmit={handleCreate} className="space-y-4">
          {error && (
            <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 p-3 text-xs text-rose-300">
              {error}
            </div>
          )}
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Client Name</label>
            <input className={inputClass} value={name} onChange={(e) => setName(e.target.value)} required placeholder="Acme Commerce" />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Contact Email</label>
            <input type="email" className={inputClass} value={contactEmail} onChange={(e) => setContactEmail(e.target.value)} required placeholder="cto@acme.example" />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Company URL (optional)</label>
            <input className={inputClass} value={companyUrl} onChange={(e) => setCompanyUrl(e.target.value)} placeholder="https://acme.example" />
          </div>
          <div>
            <label className="mb-1.5 block text-xs font-medium text-slate-300">Notes (optional)</label>
            <textarea rows={2} className={inputClass} value={notes} onChange={(e) => setNotes(e.target.value)} placeholder="Priority retainer client..." />
          </div>
          <div className="flex justify-end gap-2 pt-2">
            <button type="button" onClick={() => setCreateOpen(false)} className={btnSecondary}>Cancel</button>
            <button type="submit" disabled={submitting} className={btnPrimary}>
              {submitting ? 'Creating...' : 'Create Client'}
            </button>
          </div>
        </form>
      </Modal>

      {/* Client Portal Modal */}
      <Modal open={!!portalModal} onClose={() => setPortalModal(null)} title={`Read-Only Client Portal — ${portalModal?.clientName}`}>
        {portalModal && (
          <div className="space-y-4">
            <p className="text-xs text-slate-400">
              Share this zero-password tokenized link with your client. They can inspect live uptime,
              SSL status, maintenance logs, and download PDF reports.
            </p>
            <div className="rounded-xl border border-slate-800 bg-[#090D16] p-3 font-mono text-xs break-all text-indigo-300">
              {frontendPortalUrl}
            </div>
            <div className="flex flex-wrap gap-2">
              <button
                onClick={() => {
                  navigator.clipboard.writeText(frontendPortalUrl);
                  pushToast('emerald', 'Copied', 'Client portal link copied to clipboard.');
                }}
                className={btnPrimary}
              >
                <Copy className="h-4 w-4" /> Copy Link
              </button>
              <a
                href={frontendPortalUrl}
                target="_blank"
                rel="noreferrer"
                className={btnSecondary}
              >
                <ExternalLink className="h-4 w-4" /> Open Portal
              </a>
              <button onClick={handleRotateToken} className={btnSecondary}>
                <RefreshCw className="h-4 w-4" /> Rotate Token
              </button>
              <button
                onClick={handleDisablePortal}
                className="inline-flex items-center gap-1.5 rounded-xl border border-rose-500/30 bg-rose-500/10 px-3 py-2 text-xs font-medium text-rose-300 hover:bg-rose-500/20 cursor-pointer"
              >
                <ShieldOff className="h-3.5 w-3.5" /> Disable
              </button>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
