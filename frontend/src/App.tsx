import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth } from './context/AuthContext';
import { RealtimeProvider } from './context/RealtimeContext';
import { Layout } from './components/Layout';
import { AuthPage } from './pages/AuthPage';
import { DashboardPage } from './pages/DashboardPage';
import { ClientsPage } from './pages/ClientsPage';
import { MonitorsPage } from './pages/MonitorsPage';
import { IncidentsPage } from './pages/IncidentsPage';
import { SslPage } from './pages/SslPage';
import { MaintenancePage } from './pages/MaintenancePage';
import { AlertsPage } from './pages/AlertsPage';
import { StatusPagesPage } from './pages/StatusPagesPage';
import { IntelligencePage } from './pages/IntelligencePage';
import { SettingsPage } from './pages/SettingsPage';
import { PublicStatusPageView } from './pages/PublicStatusPageView';
import { PublicClientPortalView } from './pages/PublicClientPortalView';

function ProtectedRoute({ children }: { children: React.ReactNode }) {
  const { auth } = useAuth();
  if (!auth?.accessToken) {
    return <Navigate to="/login" replace />;
  }
  return <>{children}</>;
}

export default function App() {
  return (
    <AuthProvider>
      <RealtimeProvider>
        <BrowserRouter>
          <Routes>
            {/* Public Auth & Branded Shareable Views */}
            <Route path="/login" element={<AuthPage mode="login" />} />
            <Route path="/register" element={<AuthPage mode="register" />} />
            <Route path="/status/:slug" element={<PublicStatusPageView />} />
            <Route path="/portal/:portalSlug" element={<PublicClientPortalView />} />

            {/* Authenticated Agency Workspace */}
            <Route
              path="/"
              element={
                <ProtectedRoute>
                  <Layout />
                </ProtectedRoute>
              }
            >
              <Route index element={<DashboardPage />} />
              <Route path="clients" element={<ClientsPage />} />
              <Route path="monitors" element={<MonitorsPage />} />
              <Route path="incidents" element={<IncidentsPage />} />
              <Route path="ssl" element={<SslPage />} />
              <Route path="maintenance" element={<MaintenancePage />} />
              <Route path="alerts" element={<AlertsPage />} />
              <Route path="status-pages" element={<StatusPagesPage />} />
              <Route path="intelligence" element={<IntelligencePage />} />
              <Route path="settings" element={<SettingsPage />} />
            </Route>

            <Route path="*" element={<Navigate to="/" replace />} />
          </Routes>
        </BrowserRouter>
      </RealtimeProvider>
    </AuthProvider>
  );
}
