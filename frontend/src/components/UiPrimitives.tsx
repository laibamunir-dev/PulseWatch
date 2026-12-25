import React from 'react';
import { X } from 'lucide-react';
import type { DailyUptimePoint } from '../types/api';

export function formatDuration(seconds: number): string {
  if (seconds < 60) return `${seconds}s`;
  if (seconds < 3600) return `${Math.floor(seconds / 60)}m ${seconds % 60}s`;
  const h = Math.floor(seconds / 3600);
  const m = Math.floor((seconds % 3600) / 60);
  return `${h}h ${m}m`;
}

export function formatRelativeTime(iso?: string | null): string {
  if (!iso) return 'Never';
  const diffSec = Math.max(0, Math.floor((Date.now() - new Date(iso).getTime()) / 1000));
  if (diffSec < 10) return 'just now';
  if (diffSec < 60) return `${diffSec}s ago`;
  if (diffSec < 3600) return `${Math.floor(diffSec / 60)}m ago`;
  if (diffSec < 86400) return `${Math.floor(diffSec / 3600)}h ago`;
  return `${Math.floor(diffSec / 86400)}d ago`;
}

export function StatusBadge({ status }: { status: string }) {
  const styles: Record<string, string> = {
    Up: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30',
    Operational: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30',
    Resolved: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30',
    Completed: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30',
    Healthy: 'bg-emerald-500/15 text-emerald-300 border-emerald-500/30',
    Degraded: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
    Investigating: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
    InProgress: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
    ExpiringSoon: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
    Warning: 'bg-amber-500/15 text-amber-300 border-amber-500/30',
    Down: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
    MajorOutage: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
    Open: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
    Critical: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
    Expired: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
    Invalid: 'bg-rose-500/15 text-rose-300 border-rose-500/30',
    Paused: 'bg-slate-500/15 text-slate-300 border-slate-500/30',
    Pending: 'bg-indigo-500/15 text-indigo-300 border-indigo-500/30',
    Planned: 'bg-indigo-500/15 text-indigo-300 border-indigo-500/30',
    Info: 'bg-sky-500/15 text-sky-300 border-sky-500/30',
  };

  const dotColors: Record<string, string> = {
    Up: 'bg-emerald-400',
    Operational: 'bg-emerald-400',
    Healthy: 'bg-emerald-400',
    Down: 'bg-rose-400 animate-pulse',
    Open: 'bg-rose-400 animate-pulse',
    Critical: 'bg-rose-400 animate-pulse',
    MajorOutage: 'bg-rose-400 animate-pulse',
    Degraded: 'bg-amber-400 animate-pulse',
    Investigating: 'bg-amber-400',
  };

  return (
    <span
      className={`inline-flex items-center gap-1.5 rounded-full border px-2.5 py-0.5 text-xs font-medium ${
        styles[status] || 'bg-slate-800 text-slate-300 border-slate-700'
      }`}
    >
      {dotColors[status] && <span className={`h-1.5 w-1.5 rounded-full ${dotColors[status]}`} />}
      {status}
    </span>
  );
}

export function Card({
  children,
  className = '',
}: {
  children: React.ReactNode;
  className?: string;
}) {
  return (
    <div className={`rounded-2xl border border-slate-800/80 bg-[#0F1624]/90 backdrop-blur-sm ${className}`}>
      {children}
    </div>
  );
}

export function Modal({
  open,
  onClose,
  title,
  children,
  maxWidth = 'max-w-lg',
}: {
  open: boolean;
  onClose: () => void;
  title: string;
  children: React.ReactNode;
  maxWidth?: string;
}) {
  if (!open) return null;
  return (
    <div className="fixed inset-0 z-50 flex items-center justify-center bg-black/70 p-4 backdrop-blur-xs">
      <div className={`w-full ${maxWidth} rounded-2xl border border-slate-800 bg-[#0F1624] shadow-2xl`}>
        <div className="flex items-center justify-between border-b border-slate-800 px-6 py-4">
          <h3 className="text-base font-semibold text-white">{title}</h3>
          <button
            onClick={onClose}
            className="rounded-lg p-1 text-slate-400 hover:bg-slate-800 hover:text-white"
          >
            <X className="h-4 w-4" />
          </button>
        </div>
        <div className="max-h-[80vh] overflow-y-auto px-6 py-5">{children}</div>
      </div>
    </div>
  );
}

export function LatencySparkline({ values }: { values: number[] }) {
  if (values.length < 2) {
    return <div className="text-xs text-slate-500">Waiting for check samples...</div>;
  }

  const width = 260;
  const height = 56;
  const min = Math.min(...values);
  const max = Math.max(...values, min + 1);
  const points = values.map((v, i) => {
    const x = (i / (values.length - 1)) * width;
    const y = height - 6 - ((v - min) / (max - min)) * (height - 14);
    return `${x.toFixed(1)},${y.toFixed(1)}`;
  });

  const areaPoints = `0,${height} ${points.join(' ')} ${width},${height}`;

  return (
    <svg viewBox={`0 0 ${width} ${height}`} className="h-14 w-full overflow-visible">
      <defs>
        <linearGradient id="sparkFill" x1="0" y1="0" x2="0" y2="1">
          <stop offset="0%" stopColor="#6366f1" stopOpacity="0.35" />
          <stop offset="100%" stopColor="#6366f1" stopOpacity="0.0" />
        </linearGradient>
      </defs>
      <polygon points={areaPoints} fill="url(#sparkFill)" />
      <polyline
        fill="none"
        stroke="#818cf8"
        strokeWidth="2"
        strokeLinecap="round"
        strokeLinejoin="round"
        points={points.join(' ')}
      />
    </svg>
  );
}

export function UptimeBarStrip({ days }: { days: DailyUptimePoint[] }) {
  if (!days || days.length === 0) return null;
  return (
    <div className="flex items-end gap-[3px]">
      {days.map((d) => {
        const color =
          d.totalChecks === 0
            ? 'bg-slate-800'
            : d.uptimePercentage >= 99.5
            ? 'bg-emerald-500 hover:bg-emerald-400'
            : d.uptimePercentage >= 95
            ? 'bg-amber-500 hover:bg-amber-400'
            : 'bg-rose-500 hover:bg-rose-400';

        return (
          <div
            key={d.dateUtc}
            title={`${d.dateUtc}: ${d.uptimePercentage.toFixed(2)}% uptime (${d.totalChecks} checks, ${d.incidentCount} incidents)`}
            className={`h-7 flex-1 rounded-[3px] transition-colors ${color}`}
          />
        );
      })}
    </div>
  );
}

export const inputClass =
  'w-full rounded-xl border border-slate-700/80 bg-[#090D16] px-3.5 py-2.5 text-sm text-slate-100 placeholder-slate-500 focus:border-indigo-500 focus:outline-none focus:ring-1 focus:ring-indigo-500';

export const btnPrimary =
  'inline-flex items-center justify-center gap-2 rounded-xl bg-indigo-600 px-4 py-2.5 text-sm font-medium text-white shadow-lg shadow-indigo-600/20 transition hover:bg-indigo-500 disabled:opacity-50 cursor-pointer';

export const btnSecondary =
  'inline-flex items-center justify-center gap-2 rounded-xl border border-slate-700/80 bg-slate-800/70 px-3.5 py-2 text-sm font-medium text-slate-200 transition hover:bg-slate-800 hover:text-white disabled:opacity-50 cursor-pointer';
