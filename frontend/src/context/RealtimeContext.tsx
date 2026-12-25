import React, { createContext, useContext, useEffect, useState } from 'react';
import * as signalR from '@microsoft/signalr';
import { useAuth } from './AuthContext';
import type { IncidentBroadcast, MonitorStatusBroadcast } from '../types/api';

export interface LiveFeedEvent {
  id: string;
  kind: 'check' | 'incident';
  title: string;
  detail: string;
  status: string;
  timestampUtc: string;
  responseTimeMs?: number;
}

export interface ToastItem {
  id: string;
  tone: 'emerald' | 'rose' | 'amber' | 'indigo';
  title: string;
  message: string;
}

interface RealtimeContextValue {
  connected: boolean;
  liveFeed: LiveFeedEvent[];
  lastCheckEvent: MonitorStatusBroadcast | null;
  lastIncidentEvent: IncidentBroadcast | null;
  toasts: ToastItem[];
  pushToast: (tone: ToastItem['tone'], title: string, message: string) => void;
  dismissToast: (id: string) => void;
}

const RealtimeContext = createContext<RealtimeContextValue | null>(null);

export function RealtimeProvider({ children }: { children: React.ReactNode }) {
  const { auth } = useAuth();
  const [connected, setConnected] = useState(false);
  const [liveFeed, setLiveFeed] = useState<LiveFeedEvent[]>([]);
  const [lastCheckEvent, setLastCheckEvent] = useState<MonitorStatusBroadcast | null>(null);
  const [lastIncidentEvent, setLastIncidentEvent] = useState<IncidentBroadcast | null>(null);
  const [toasts, setToasts] = useState<ToastItem[]>([]);

  const pushToast = (tone: ToastItem['tone'], title: string, message: string) => {
    const id = `${Date.now()}-${Math.random().toString(36).slice(2, 7)}`;
    setToasts((prev) => [{ id, tone, title, message }, ...prev].slice(0, 4));
    window.setTimeout(() => {
      setToasts((prev) => prev.filter((t) => t.id !== id));
    }, 5500);
  };

  const dismissToast = (id: string) => setToasts((prev) => prev.filter((t) => t.id !== id));

  useEffect(() => {
    if (!auth?.accessToken) {
      setConnected(false);
      return;
    }

    const connection = new signalR.HubConnectionBuilder()
      .withUrl('/hubs/monitoring', {
        accessTokenFactory: () => auth.accessToken,
      })
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connection.on('MonitorChecked', (payload: MonitorStatusBroadcast) => {
      setLastCheckEvent(payload);
      setLiveFeed((prev) =>
        [
          {
            id: `${payload.monitorId}-${payload.checkedAtUtc}`,
            kind: 'check' as const,
            title: payload.monitorName,
            detail:
              payload.status === 'Up'
                ? `HTTP ${payload.statusCode ?? 200} • ${payload.responseTimeMs} ms`
                : payload.diagnosticMessage || `${payload.failureType} (${payload.responseTimeMs} ms)`,
            status: payload.status,
            timestampUtc: payload.checkedAtUtc,
            responseTimeMs: payload.responseTimeMs,
          },
          ...prev,
        ].slice(0, 25)
      );
    });

    connection.on('IncidentChanged', (payload: IncidentBroadcast) => {
      setLastIncidentEvent(payload);
      setLiveFeed((prev) =>
        [
          {
            id: `${payload.incidentId}-${payload.occurredAtUtc}`,
            kind: 'incident' as const,
            title: `Incident ${payload.status}: ${payload.monitorName}`,
            detail: payload.diagnosticSummary,
            status: payload.status,
            timestampUtc: payload.occurredAtUtc,
          },
          ...prev,
        ].slice(0, 25)
      );

      if (payload.status === 'Open') {
        pushToast('rose', `Outage Detected: ${payload.monitorName}`, payload.diagnosticSummary);
      } else if (payload.status === 'Resolved') {
        pushToast('emerald', `Recovered: ${payload.monitorName}`, 'Service is back online.');
      }
    });

    connection.onreconnecting(() => setConnected(false));
    connection.onreconnected(() => setConnected(true));
    connection.onclose(() => setConnected(false));

    connection
      .start()
      .then(() => setConnected(true))
      .catch(() => setConnected(false));

    return () => {
      connection.stop().catch(() => {});
    };
  }, [auth?.accessToken]);

  return (
    <RealtimeContext.Provider
      value={{ connected, liveFeed, lastCheckEvent, lastIncidentEvent, toasts, pushToast, dismissToast }}
    >
      {children}
    </RealtimeContext.Provider>
  );
}

export function useRealtime() {
  const ctx = useContext(RealtimeContext);
  if (!ctx) throw new Error('useRealtime must be used inside RealtimeProvider');
  return ctx;
}
