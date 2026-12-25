import React, { useState } from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Activity,
  AlertTriangle,
  Bell,
  Building2,
  Globe,
  LayoutDashboard,
  Lock,
  LogOut,
  Menu,
  Radio,
  Settings,
  Sparkles,
  Wrench,
  X,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { useRealtime } from '../context/RealtimeContext';

const navGroups = [
  {
    label: 'Monitoring',
    items: [
      { to: '/', label: 'Agency Overview', icon: LayoutDashboard, end: true },
      { to: '/monitors', label: 'Monitors', icon: Activity },
      { to: '/incidents', label: 'Incidents', icon: AlertTriangle },
      { to: '/ssl', label: 'SSL Certificates', icon: Lock },
    ],
  },
  {
    label: 'Agency Ops',
    items: [
      { to: '/clients', label: 'Clients & Portals', icon: Building2 },
      { to: '/maintenance', label: 'Maintenance', icon: Wrench },
      { to: '/status-pages', label: 'Status Pages', icon: Globe },
      { to: '/alerts', label: 'Alert Channels', icon: Bell },
    ],
  },
  {
    label: 'Intelligence & Platform',
    items: [
      { to: '/intelligence', label: 'Deploys & SLA', icon: Sparkles },
      { to: '/settings', label: 'API Keys & Billing', icon: Settings },
    ],
  },
];

export function Layout() {
  const { auth, logout } = useAuth();
  const { connected, toasts, dismissToast } = useRealtime();
  const navigate = useNavigate();
  const [mobileOpen, setMobileOpen] = useState(false);

  const handleLogout = () => {
    logout();
    navigate('/login');
  };

  const sidebarContent = (
    <div className="flex h-full flex-col justify-between">
      <div>
        <div className="flex items-center justify-between border-b border-slate-800/80 px-5 py-4">
          <div className="flex items-center gap-2.5">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-indigo-500 to-cyan-400 shadow-lg shadow-indigo-500/25">
              <Radio className="h-5 w-5 text-white" />
            </div>
            <div>
              <div className="text-sm font-bold tracking-tight text-white">PulseWatch</div>
              <div className="max-w-[140px] truncate text-[11px] text-slate-400">
                {auth?.workspaceName || 'Agency'}
              </div>
            </div>
          </div>
          <button
            onClick={() => setMobileOpen(false)}
            className="rounded-lg p-1 text-slate-400 hover:bg-slate-800 lg:hidden"
          >
            <X className="h-5 w-5" />
          </button>
        </div>

        <nav className="space-y-6 px-3 py-5">
          {navGroups.map((group) => (
            <div key={group.label}>
              <div className="mb-2 px-3 text-[10px] font-semibold uppercase tracking-wider text-slate-500">
                {group.label}
              </div>
              <div className="space-y-1">
                {group.items.map((item) => {
                  const Icon = item.icon;
                  return (
                    <NavLink
                      key={item.to}
                      to={item.to}
                      end={item.end}
                      onClick={() => setMobileOpen(false)}
                      className={({ isActive }) =>
                        `flex items-center gap-3 rounded-xl px-3 py-2 text-sm font-medium transition ${
                          isActive
                            ? 'bg-indigo-500/15 text-indigo-300 shadow-xs ring-1 ring-indigo-500/30'
                            : 'text-slate-400 hover:bg-slate-800/60 hover:text-slate-100'
                        }`
                      }
                    >
                      <Icon className="h-4 w-4 shrink-0" />
                      <span>{item.label}</span>
                    </NavLink>
                  );
                })}
              </div>
            </div>
          ))}
        </nav>
      </div>

      <div className="border-t border-slate-800/80 p-4">
        <div className="mb-3 flex items-center justify-between rounded-xl bg-slate-900/80 px-3 py-2">
          <span className="text-xs text-slate-400">SignalR Stream</span>
          <span className="inline-flex items-center gap-1.5 text-xs font-medium">
            <span
              className={`h-2 w-2 rounded-full ${
                connected ? 'bg-emerald-400 animate-pulse' : 'bg-amber-400'
              }`}
            />
            <span className={connected ? 'text-emerald-300' : 'text-amber-300'}>
              {connected ? 'Live' : 'Connecting'}
            </span>
          </span>
        </div>

        <div className="flex items-center justify-between gap-2">
          <div className="min-w-0">
            <div className="truncate text-xs font-medium text-slate-200">{auth?.fullName}</div>
            <div className="truncate text-[11px] text-slate-500">{auth?.email}</div>
          </div>
          <button
            onClick={handleLogout}
            title="Sign out"
            className="rounded-lg p-2 text-slate-400 transition hover:bg-rose-500/10 hover:text-rose-300 cursor-pointer"
          >
            <LogOut className="h-4 w-4" />
          </button>
        </div>
      </div>
    </div>
  );

  return (
    <div className="flex min-h-screen bg-[#090D16] text-slate-100">
      {/* Desktop Sidebar */}
      <aside className="hidden w-64 shrink-0 border-r border-slate-800/80 bg-[#0B1120] lg:block">
        <div className="sticky top-0 h-screen overflow-y-auto">{sidebarContent}</div>
      </aside>

      {/* Mobile Sidebar */}
      {mobileOpen && (
        <div className="fixed inset-0 z-50 flex lg:hidden">
          <div className="w-64 bg-[#0B1120] border-r border-slate-800">{sidebarContent}</div>
          <div className="flex-1 bg-black/60" onClick={() => setMobileOpen(false)} />
        </div>
      )}

      {/* Main Content */}
      <div className="flex min-w-0 flex-1 flex-col">
        <header className="sticky top-0 z-30 flex items-center justify-between border-b border-slate-800/80 bg-[#090D16]/85 px-4 py-3 backdrop-blur-md lg:hidden">
          <button
            onClick={() => setMobileOpen(true)}
            className="rounded-lg p-2 text-slate-300 hover:bg-slate-800"
          >
            <Menu className="h-5 w-5" />
          </button>
          <span className="text-sm font-bold text-white">PulseWatch</span>
          <span className={`h-2 w-2 rounded-full ${connected ? 'bg-emerald-400' : 'bg-amber-400'}`} />
        </header>

        <main className="mx-auto w-full max-w-7xl flex-1 px-4 py-6 sm:px-6 lg:px-8">
          <Outlet />
        </main>
      </div>

      {/* Live Toast Notifications */}
      <div className="fixed right-4 bottom-4 z-50 flex w-80 flex-col gap-2">
        {toasts.map((t) => {
          const border =
            t.tone === 'rose'
              ? 'border-rose-500/40 bg-rose-950/90'
              : t.tone === 'emerald'
              ? 'border-emerald-500/40 bg-emerald-950/90'
              : t.tone === 'amber'
              ? 'border-amber-500/40 bg-amber-950/90'
              : 'border-indigo-500/40 bg-indigo-950/90';

          return (
            <div key={t.id} className={`rounded-xl border p-3.5 shadow-xl backdrop-blur-md ${border}`}>
              <div className="flex items-start justify-between gap-2">
                <div>
                  <div className="text-xs font-semibold text-white">{t.title}</div>
                  <div className="mt-0.5 text-xs text-slate-300">{t.message}</div>
                </div>
                <button
                  onClick={() => dismissToast(t.id)}
                  className="text-slate-400 hover:text-white"
                >
                  <X className="h-3.5 w-3.5" />
                </button>
              </div>
            </div>
          );
        })}
      </div>
    </div>
  );
}
