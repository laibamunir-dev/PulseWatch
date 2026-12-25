import React, { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Activity, GitBranch, Radio, ShieldCheck, Wrench } from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { btnPrimary, inputClass } from '../components/UiPrimitives';

export function AuthPage({ mode }: { mode: 'login' | 'register' }) {
  const { login, register } = useAuth();
  const navigate = useNavigate();

  const [workspaceName, setWorkspaceName] = useState('');
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(false);

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setLoading(true);
    try {
      if (mode === 'login') {
        await login(email, password);
      } else {
        await register(workspaceName, fullName, email, password);
      }
      navigate('/');
    } catch (err) {
      setError(err instanceof Error ? err.message : 'Authentication failed.');
    } finally {
      setLoading(false);
    }
  };

  return (
    <div className="grid min-h-screen bg-[#090D16] lg:grid-cols-2">
      {/* Left Hero Panel */}
      <div className="relative hidden flex-col justify-between overflow-hidden border-r border-slate-800/80 bg-gradient-to-br from-[#0B1120] via-[#0F172A] to-[#111827] p-12 lg:flex">
        <div className="pointer-events-none absolute -top-24 -left-24 h-96 w-96 rounded-full bg-indigo-600/15 blur-3xl" />
        <div className="pointer-events-none absolute -right-24 -bottom-24 h-96 w-96 rounded-full bg-cyan-500/10 blur-3xl" />

        <div className="relative flex items-center gap-3">
          <div className="flex h-10 w-10 items-center justify-center rounded-xl bg-gradient-to-br from-indigo-500 to-cyan-400 shadow-lg shadow-indigo-500/30">
            <Radio className="h-5 w-5 text-white" />
          </div>
          <span className="text-lg font-bold tracking-tight text-white">PulseWatch</span>
        </div>

        <div className="relative max-w-md space-y-6">
          <h1 className="text-4xl font-bold leading-tight tracking-tight text-white">
            More than uptime monitoring. Built for agencies.
          </h1>
          <p className="text-sm leading-relaxed text-slate-400">
            Monitor every client website & API, diagnose outages with GitHub deployment intelligence,
            track maintenance logs, and share executive PDF reports from one workspace.
          </p>

          <div className="grid gap-3 pt-2">
            {[
              { icon: GitBranch, title: 'Deployment-to-Incident Correlation', desc: 'Instant GitHub webhook correlation within 45 min of deploys.' },
              { icon: Wrench, title: 'Client Maintenance & Portal', desc: 'Zero-password client portals with QuestPDF reliability reports.' },
              { icon: ShieldCheck, title: 'SSRF-Safe Checks & TLS Inspector', desc: 'Verified failures, SSL expiry alerts, and Polly webhook retries.' },
              { icon: Activity, title: 'Live SignalR Telemetry', desc: 'Real-time check streams and agency-wide reliability overviews.' },
            ].map((item) => {
              const Icon = item.icon;
              return (
                <div key={item.title} className="flex items-start gap-3 rounded-xl border border-slate-800/80 bg-slate-900/40 p-3.5">
                  <div className="rounded-lg bg-indigo-500/15 p-2 text-indigo-300">
                    <Icon className="h-4 w-4" />
                  </div>
                  <div>
                    <div className="text-xs font-semibold text-slate-100">{item.title}</div>
                    <div className="text-xs text-slate-400">{item.desc}</div>
                  </div>
                </div>
              );
            })}
          </div>
        </div>

        <div className="relative text-xs text-slate-500">
          ASP.NET Core 8 Clean Architecture • PostgreSQL • SignalR • QuestPDF
        </div>
      </div>

      {/* Right Auth Form */}
      <div className="flex items-center justify-center p-6 sm:p-12">
        <div className="w-full max-w-md space-y-6">
          <div className="flex items-center gap-2.5 lg:hidden">
            <div className="flex h-9 w-9 items-center justify-center rounded-xl bg-gradient-to-br from-indigo-500 to-cyan-400">
              <Radio className="h-5 w-5 text-white" />
            </div>
            <span className="text-base font-bold text-white">PulseWatch</span>
          </div>

          <div>
            <h2 className="text-2xl font-bold text-white">
              {mode === 'login' ? 'Welcome back' : 'Create your agency workspace'}
            </h2>
            <p className="mt-1 text-sm text-slate-400">
              {mode === 'login'
                ? 'Sign in to view live client reliability and incidents.'
                : 'Start monitoring client sites & APIs in under 60 seconds.'}
            </p>
          </div>

          {error && (
            <div className="rounded-xl border border-rose-500/30 bg-rose-500/10 px-4 py-3 text-sm text-rose-300">
              {error}
            </div>
          )}

          <form onSubmit={handleSubmit} className="space-y-4">
            {mode === 'register' && (
              <>
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-300">Agency / Workspace Name</label>
                  <input
                    className={inputClass}
                    placeholder="e.g. PulseCraft Studio"
                    value={workspaceName}
                    onChange={(e) => setWorkspaceName(e.target.value)}
                    required
                  />
                </div>
                <div>
                  <label className="mb-1.5 block text-xs font-medium text-slate-300">Full Name</label>
                  <input
                    className={inputClass}
                    placeholder="e.g. Laiba Munir"
                    value={fullName}
                    onChange={(e) => setFullName(e.target.value)}
                    required
                  />
                </div>
              </>
            )}

            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Email Address</label>
              <input
                type="email"
                className={inputClass}
                placeholder="you@agency.dev"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                required
              />
            </div>

            <div>
              <label className="mb-1.5 block text-xs font-medium text-slate-300">Password</label>
              <input
                type="password"
                className={inputClass}
                placeholder={mode === 'register' ? 'Min 8 chars, upper, lower & digit' : '••••••••'}
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
              />
            </div>

            <button type="submit" disabled={loading} className={`${btnPrimary} w-full`}>
              {loading ? 'Please wait...' : mode === 'login' ? 'Sign In' : 'Create Workspace'}
            </button>
          </form>

          <div className="text-center text-sm text-slate-400">
            {mode === 'login' ? (
              <>
                New to PulseWatch?{' '}
                <Link to="/register" className="font-medium text-indigo-400 hover:text-indigo-300">
                  Create an agency workspace
                </Link>
              </>
            ) : (
              <>
                Already have an account?{' '}
                <Link to="/login" className="font-medium text-indigo-400 hover:text-indigo-300">
                  Sign in
                </Link>
              </>
            )}
          </div>
        </div>
      </div>
    </div>
  );
}
