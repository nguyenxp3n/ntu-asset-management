import React from 'react';
import { BrowserRouter, Navigate, Route, Routes } from 'react-router-dom';
import { AuthProvider, useAuth } from './context/AuthContext';
import { AppLayout } from './components/AppLayout';
import { LoginPage } from './pages/LoginPage';
import { ChangePasswordPage } from './pages/ChangePasswordPage';
import { DashboardPage } from './pages/DashboardPage';
import { AdminUsersPage } from './pages/AdminUsersPage';
import { AdminDelegationsPage } from './pages/AdminDelegationsPage';
import { OrganizationPage } from './pages/OrganizationPage';
import { AuditLogsPage } from './pages/AuditLogsPage';
import { AssetsPage } from './pages/AssetsPage';
import { TransfersPage } from './pages/TransfersPage';
import { DisposalsPage } from './pages/DisposalsPage';
import { InventoryPage } from './pages/InventoryPage';
import { MaintenanceIncidentsPage } from './pages/MaintenanceIncidentsPage';
import { AuditQrPage } from './pages/AuditQrPage';
import { OperationsUsagePage } from './pages/OperationsUsagePage';
import { PublicDisclosurePage } from './pages/PublicDisclosurePage';
import { ForbiddenPage } from './pages/ForbiddenPage';
import type { SystemRole } from './types/api';

function RequireAuth({ children }: { children: React.ReactNode }) {
  const { user, loading, requirePasswordChange } = useAuth();
  if (loading) return <div className="min-h-screen flex items-center justify-center text-slate-500 text-sm">Đang tải...</div>;
  if (!user) return <Navigate to="/login" replace />;
  if (requirePasswordChange) return <Navigate to="/change-password" replace />;
  return <>{children}</>;
}

function RequireRole({ roles, children }: { roles: SystemRole[]; children: React.ReactNode }) {
  const { hasRole } = useAuth();
  if (!hasRole(...roles)) return <ForbiddenPage />;
  return <>{children}</>;
}

function RequireChangePasswordAuth({ children }: { children: React.ReactNode }) {
  const { user, loading } = useAuth();
  if (loading) return <div className="min-h-screen flex items-center justify-center text-slate-500 text-sm">Đang tải...</div>;
  if (!user) return <Navigate to="/login" replace />;
  return <>{children}</>;
}

function PublicOrShellDisclosure() {
  const { loading } = useAuth();
  if (loading) return null;
  return <PublicDisclosurePage />;
}

export default function App() {
  return (
    <AuthProvider>
      <BrowserRouter>
        <Routes>
          <Route path="/login" element={<LoginPage />} />
          <Route
            path="/change-password"
            element={
              <RequireChangePasswordAuth>
                <ChangePasswordPage />
              </RequireChangePasswordAuth>
            }
          />
          <Route path="/cong-khai-public" element={<PublicOrShellDisclosure />} />
          <Route
            path="/"
            element={
              <RequireAuth>
                <AppLayout />
              </RequireAuth>
            }
          >
            <Route index element={<DashboardPage />} />
            <Route path="assets" element={<AssetsPage />} />
            <Route path="transfers" element={<TransfersPage />} />
            <Route path="disposals" element={<DisposalsPage />} />
            <Route path="inventory" element={<InventoryPage />} />
            <Route path="maintenance" element={<MaintenanceIncidentsPage />} />
            <Route path="audit-qr" element={<AuditQrPage />} />
            <Route path="operations" element={<OperationsUsagePage />} />
            <Route path="cong-khai" element={<PublicDisclosurePage />} />
            <Route path="organization" element={<OrganizationPage />} />
            <Route
              path="audit-logs"
              element={
                <RequireRole roles={['INFRA_IT_ADMIN', 'RECTOR', 'FINANCE_STAFF', 'AUDITOR']}>
                  <AuditLogsPage />
                </RequireRole>
              }
            />
            <Route
              path="admin/users"
              element={
                <RequireRole roles={['INFRA_IT_ADMIN']}>
                  <AdminUsersPage />
                </RequireRole>
              }
            />
            <Route
              path="admin/delegations"
              element={
                <RequireRole roles={['INFRA_IT_ADMIN', 'RECTOR']}>
                  <AdminDelegationsPage />
                </RequireRole>
              }
            />
            <Route path="*" element={<Navigate to="/" replace />} />
          </Route>
        </Routes>
      </BrowserRouter>
    </AuthProvider>
  );
}
