import React, { useCallback, useEffect, useState } from 'react';
import {
  AlertTriangle,
  CheckCircle2,
  GitBranch,
  MessageSquarePlus,
  UserCheck,
} from 'lucide-react';
import { apiRequest } from '../lib/api';
import { useRealtime } from '../context/RealtimeContext';
import type { IncidentDetail, IncidentStatus, IncidentSummary, WorkspaceMember } from '../types/api';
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

export function IncidentsPage() {
  const { pushToast, lastIncidentEvent } = useRealtime();
  const [incidents, setIncidents] = useState<IncidentSummary[]>([]);
  const [members, setMembers] = useState<WorkspaceMember[]>([]);
  const [statusFilter, setStatusFilter] = useState<string>('');
  const [loading, setLoading] = useState(true);

  const [selected, setSelected] = useState<IncidentDetail | null>(null);
  const [noteText, setNoteText] = useState('');
  const [saving, setSaving] = useState(false);

  const load = useCallback(async () => {
    try {
      const qs = statusFilter ? `?status=${statusFilter}` : '';
      const [incData, memData] = await Promise.all([
        apiRequest<IncidentSummary[]>(`/api/v1/incidents${qs}`),
        apiRequest<WorkspaceMember[]>('/api/v1/workspace/members'),
      ]);
      setIncidents(incData);
      setMembers(memData);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load incidents.');
    } finally {
      setLoading(false);
    }
  }, [statusFilter, pushToast]);

  useEffect(() => {
    load();
  }, [load]);

  useEffect(() => {
    if (lastIncidentEvent) load();
  }, [lastIncidentEvent, load]);

  const openDetail = async (id: string) => {
    try {
      const detail = await apiRequest<IncidentDetail>(`/api/v1/incidents/${id}`);
      setSelected(detail);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to load incident detail.');
    }
  };

  const handleAssign = async (assigneeUserId: string) => {
    if (!selected) return;
    setSaving(true);
    try {
      await apiRequest(`/api/v1/incidents/${selected.incident.id}/assign`, {
        method: 'PATCH',
        body: JSON.stringify({ assigneeUserId: assigneeUserId || null }),
      });
      pushToast('indigo', 'Assigned', 'Incident assignment updated.');
      await openDetail(selected.incident.id);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not assign incident.');
    } finally {
      setSaving(false);
    }
  };

  const handleStatusChange = async (nextStatus: IncidentStatus) => {
    if (!selected) return;
    setSaving(true);
    try {
      await apiRequest(`/api/v1/incidents/${selected.incident.id}/status`, {
        method: 'PATCH',
        body: JSON.stringify({ status: nextStatus, note: noteText || null }),
      });
      setNoteText('');
      pushToast('emerald', 'Status Updated', `Incident marked as ${nextStatus}.`);
      await openDetail(selected.incident.id);
      load();
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Could not update status.');
    } finally {
      setSaving(false);
    }
  };

  const handleAddNote = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selected || !noteText.trim()) return;
    setSaving(true);
    try {
      await apiRequest(`/api/v1/incidents/${selected.incident.id}/notes`, {
        method: 'POST',
        body: JSON.stringify({ note: noteText }),
      });
      setNoteText('');
      await openDetail(selected.incident.id);
    } catch (err) {
      pushToast('rose', 'Error', err instanceof Error ? err.message : 'Failed to add note.');
    } finally {
      setSaving(false);
    }
  };

  return (
    <div className="space-y-6">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <div>
          <h1 className="text-2xl font-bold text-white">Incident Management & Diagnostics</h1>
          <p className="mt-1 text-sm text-slate-400">
            Actionable failure diagnostics, GitHub deployment correlation, developer assignment, and audit timelines.
          </p>
        </div>
        <select
          value={statusFilter}
          onChange={(e) => setStatusFilter(e.target.value)}
          className="rounded-xl border border-slate-700/80 bg-[#0F1624] px-3.5 py-2 text-sm text-slate-200 focus:border-indigo-500 focus:outline-none"
        >
          <option value="">All Incidents</option>
          <option value="Open">Open</option>
          <option value="Investigating">Investigating</option>
          <option value="Resolved">Resolved</option>
        </select>
      </div>

      {loading ? (
        <div className="text-sm text-slate-400">Loading incidents...</div>
      ) : incidents.length === 0 ? (
        <Card className="p-12 text-center">
          <CheckCircle2 className="mx-auto h-10 w-10 text-emerald-500" />
          <h3 className="mt-3 text-base font-semibold text-white">No incidents recorded</h3>
          <p className="mt-1 text-sm text-slate-400">
            Confirmed outages (after failure verification retries) will appear here automatically.
          </p>
        </Card>
      ) : (
        <div className="space-y-3">
          {incidents.map((inc) => (
            <Card
              key={inc.id}
              className="p-5 transition hover:border-slate-700 cursor-pointer"
            >
              <div onClick={() => openDetail(inc.id)}>
                <div className="flex flex-wrap items-center justify-between gap-2">
                  <div className="flex flex-wrap items-center gap-2.5">
                    <StatusBadge status={inc.status} />
                    <span className="font-semibold text-white">{inc.monitorName}</span>
                    <span className="text-xs text-slate-400">({inc.clientName})</span>
                    <span className="rounded bg-slate-800 px-2 py-0.5 font-mono text-[11px] text-rose-300">
                      {inc.failureType}
                      {inc.httpStatusCode ? ` • HTTP ${inc.httpStatusCode}` : ''}
                    </span>
                  </div>
                  <div className="flex items-center gap-3 text-xs text-slate-400">
                    <span>Duration: <strong className="text-slate-200">{formatDuration(inc.durationSeconds)}</strong></span>
                    <span>{formatRelativeTime(inc.startedAtUtc)}</span>
                  </div>
                </div>

                <p className="mt-2.5 text-sm text-slate-300">{inc.diagnosticSummary}</p>
                <div className="mt-2 flex flex-wrap items-center justify-between gap-2 text-xs text-slate-400">
                  <span>
                    <strong className="text-indigo-300">Suggested Fix:</strong> {inc.suggestedAction}
                  </span>
                  {inc.assignedToName && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-slate-800 px-2.5 py-0.5 text-slate-300">
                      <UserCheck className="h-3 w-3 text-indigo-400" /> {inc.assignedToName}
                    </span>
                  )}
                </div>
              </div>
            </Card>
          ))}
        </div>
      )}

      {/* Incident Detail & Timeline Modal */}
      <Modal
        open={!!selected}
        onClose={() => setSelected(null)}
        title={selected ? `Incident Triage — ${selected.incident.monitorName}` : ''}
        maxWidth="max-w-3xl"
      >
        {selected && (
          <div className="space-y-5">
            <div className="flex flex-wrap items-center justify-between gap-3">
              <div className="flex items-center gap-2">
                <StatusBadge status={selected.incident.status} />
                <span className="font-mono text-xs text-rose-300">{selected.incident.failureType}</span>
                <span className="text-xs text-slate-400">• {selected.recentIncidentsCount30d} incident(s) in last 30d</span>
              </div>
              <span className="text-xs text-slate-400">
                Duration: <strong className="text-white">{formatDuration(selected.incident.durationSeconds)}</strong>
              </span>
            </div>

            {selected.deploymentCorrelationSummary && (
              <div className="flex items-start gap-3 rounded-xl border border-amber-500/35 bg-amber-500/10 p-4">
                <GitBranch className="mt-0.5 h-5 w-5 shrink-0 text-amber-400" />
                <div>
                  <div className="text-xs font-semibold text-amber-300">Deployment-to-Incident Intelligence</div>
                  <p className="mt-0.5 text-xs text-amber-100">{selected.deploymentCorrelationSummary}</p>
                </div>
              </div>
            )}

            <div className="rounded-xl border border-slate-800 bg-[#090D16] p-4 space-y-2">
              <div className="flex items-center gap-2 text-xs font-semibold text-rose-300">
                <AlertTriangle className="h-4 w-4" /> Actionable Diagnostics
              </div>
              <p className="text-sm text-slate-200">{selected.incident.diagnosticSummary}</p>
              <p className="text-xs text-slate-400">
                <strong className="text-slate-200">Recommended Next Step:</strong> {selected.incident.suggestedAction}
              </p>
              {selected.previousSuccessfulCheckAtUtc && (
                <p className="text-[11px] text-slate-500">
                  Last healthy check before outage: {new Date(selected.previousSuccessfulCheckAtUtc).toLocaleString()}
                </p>
              )}
            </div>

            {/* Assignment & Status Actions */}
            <div className="grid gap-3 sm:grid-cols-2">
              <div>
                <label className="mb-1.5 block text-xs font-medium text-slate-400">Assigned Developer</label>
                <select
                  className={inputClass}
                  value={selected.incident.assignedToUserId ?? ''}
                  disabled={saving}
                  onChange={(e) => handleAssign(e.target.value)}
                >
                  <option value="">Unassigned</option>
                  {members.map((m) => (
                    <option key={m.userId} value={m.userId}>
                      {m.fullName} ({m.role})
                    </option>
                  ))}
                </select>
              </div>
              <div className="flex items-end gap-2">
                {selected.incident.status === 'Open' && (
                  <button
                    disabled={saving}
                    onClick={() => handleStatusChange('Investigating')}
                    className={`${btnSecondary} flex-1`}
                  >
                    Mark Investigating
                  </button>
                )}
                {selected.incident.status !== 'Resolved' && (
                  <button
                    disabled={saving}
                    onClick={() => handleStatusChange('Resolved')}
                    className={`${btnPrimary} flex-1 bg-emerald-600 hover:bg-emerald-500`}
                  >
                    Resolve Incident
                  </button>
                )}
              </div>
            </div>

            {/* Add Timeline Note */}
            <form onSubmit={handleAddNote} className="flex gap-2">
              <input
                className={inputClass}
                placeholder="Add investigation finding or root-cause note to timeline..."
                value={noteText}
                onChange={(e) => setNoteText(e.target.value)}
              />
              <button type="submit" disabled={saving || !noteText.trim()} className={btnSecondary}>
                <MessageSquarePlus className="h-4 w-4" /> Add Note
              </button>
            </form>

            {/* Timeline */}
            <div>
              <div className="mb-2.5 text-xs font-semibold text-slate-300">Audit Timeline</div>
              <div className="space-y-2.5 border-l border-slate-800 pl-4">
                {selected.timeline.map((ev) => (
                  <div key={ev.id} className="relative rounded-xl border border-slate-800/80 bg-[#090D16] p-3">
                    <span className="absolute -left-[21px] top-4 h-2.5 w-2.5 rounded-full border-2 border-[#0F1624] bg-indigo-400" />
                    <div className="flex items-center justify-between gap-2 text-[11px]">
                      <span className="font-semibold text-indigo-300">{ev.eventType} • {ev.actorName}</span>
                      <span className="text-slate-500">{new Date(ev.occurredAtUtc).toLocaleString()}</span>
                    </div>
                    <p className="mt-1 text-xs text-slate-300">{ev.message}</p>
                  </div>
                ))}
              </div>
            </div>
          </div>
        )}
      </Modal>
    </div>
  );
}
