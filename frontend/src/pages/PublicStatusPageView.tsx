import React, { useEffect, useState } from 'react';
import { useParams, useSearchParams } from 'react-router-dom';
import { AlertTriangle, CheckCircle2, Radio } from 'lucide-react';
import { apiRequest } from '../lib/api';
import type { PublicStatusPage } from '../types/api';
import { Card, StatusBadge, UptimeBarStrip } from '../components/UiPrimitives';

export function PublicStatusPageView() {
  const { slug } = useParams();
  const [searchParams] = useSearchParams();
  const token = searchParams.get('token');

  const [page, setPage] = useState<PublicStatusPage | null>(null);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!slug) return;
    const qs = token ? `?token=${encodeURIComponent(token)}` : '';
    apiRequest<PublicStatusPage>(`/api/v1/public/status/${slug}${qs}`, { skipAuth: true })
      .then(setPage)
      .catch((err) => setError(err instanceof Error ? err.message : 'Status page unavailable.'));
  }, [slug, token]);

  if (error) {
    return (
      <div className="flex min-h-screen items-center justify-center bg-[#090D16] p-6">
        <Card className="max-w-md p-8 text-center">
          <AlertTriangle className="mx-auto h-10 w-10 text-rose-400" />
          <h1 className="mt-3 text-lg font-bold text-white">Status Page Unavailable</h1>
          <p className="mt-1 text-sm text-slate-400">{error}</p>
        </Card>
      </div>
    );
  }

  if (!page) {
    return <div className="flex min-h-screen items-center justify-center bg-[#090D16] text-sm text-slate-400">Loading status page...</div>;
  }

  const bannerColor =
    page.overallState === 'Operational'
      ? 'border-emerald-500/30 bg-emerald-500/10 text-emerald-200'
      : page.overallState === 'Degraded'
      ? 'border-amber-500/30 bg-amber-500/10 text-amber-200'
      : 'border-rose-500/30 bg-rose-500/10 text-rose-200';

  return (
    <div className="min-h-screen bg-[#090D16] px-4 py-10 text-slate-100">
      <div className="mx-auto max-w-4xl space-y-6">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-3">
            <div className="flex h-10 w-10 items-center justify-center rounded-xl" style={{ backgroundColor: page.brandColorHex }}>
              <Radio className="h-5 w-5 text-white" />
            </div>
            <div>
              <h1 className="text-2xl font-bold text-white">{page.title}</h1>
              {page.description && <p className="text-sm text-slate-400">{page.description}</p>}
            </div>
          </div>
          <span className="text-xs text-slate-500">Updated {new Date(page.generatedAtUtc).toLocaleTimeString()}</span>
        </div>

        <div className={`flex items-center gap-3 rounded-2xl border p-5 ${bannerColor}`}>
          {page.overallState === 'Operational' ? <CheckCircle2 className="h-6 w-6" /> : <AlertTriangle className="h-6 w-6" />}
          <span className="text-lg font-semibold">
            {page.overallState === 'Operational'
              ? 'All Systems Operational'
              : page.overallState === 'Degraded'
              ? 'Partial System Degradation'
              : 'Major Service Outage'}
          </span>
        </div>

        <Card className="divide-y divide-slate-800/80">
          {page.monitors.map((m) => (
            <div key={m.monitorId} className="space-y-2.5 p-5">
              <div className="flex items-center justify-between gap-2">
                <span className="font-semibold text-white">{m.name}</span>
                <div className="flex items-center gap-3">
                  <span className="font-mono text-xs text-slate-300">{m.uptime30DaysPercent.toFixed(2)}% (30d)</span>
                  <StatusBadge status={m.currentStatus} />
                </div>
              </div>
              <UptimeBarStrip days={m.dailyHistory} />
            </div>
          ))}
        </Card>

        {page.activeIncidents.length > 0 && (
          <Card className="p-5 space-y-3">
            <h2 className="text-sm font-semibold text-white">Active Incidents</h2>
            {page.activeIncidents.map((i) => (
              <div key={i.incidentId} className="rounded-xl border border-rose-500/25 bg-rose-500/5 p-3.5">
                <div className="flex items-center justify-between">
                  <span className="font-semibold text-white">{i.monitorName}</span>
                  <StatusBadge status={i.status} />
                </div>
                <p className="mt-1 text-xs text-slate-300">{i.diagnosticSummary}</p>
              </div>
            ))}
          </Card>
        )}

        <div className="text-center text-xs text-slate-500">Powered by PulseWatch</div>
      </div>
    </div>
  );
}
