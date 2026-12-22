import { useState } from 'react';
import { NavLink, Outlet, useNavigate } from 'react-router-dom';
import {
  Activity,
  ArrowLeftRight,
  Boxes,
  Building2,
  FileSearch,
  Globe,
  Landmark,
  LayoutDashboard,
  LogOut,
  Menu,
  PackageCheck,
  QrCode,
  ShieldCheck,
  Trash2,
  UserCheck,
  Users,
  Wrench,
  X,
} from 'lucide-react';
import { useAuth } from '../context/AuthContext';
import { ROLE_LABELS } from '../types/api';

export function AppLayout() {
  const { user, logout, hasRole } = useAuth();
  const navigate = useNavigate();
  const [sidebarOpen, setSidebarOpen] = useState(false);

  const handleLogout = async () => {
    await logout();
    navigate('/login');
  };

  const navLinkClass = ({ isActive }: { isActive: boolean }) =>
    `flex items-center gap-3 px-3 py-2.5 rounded-lg text-sm font-medium transition-colors ${
      isActive
        ? 'bg-[#0B3D91] text-white shadow-sm'
        : 'text-slate-700 hover:bg-slate-100 hover:text-slate-900'
    }`;

  return (
    <div className="min-h-screen flex bg-slate-50">
      {/* Mobile overlay */}
      {sidebarOpen && (
        <div
          className="fixed inset-0 bg-slate-900/40 z-30 lg:hidden"
          onClick={() => setSidebarOpen(false)}
        />
      )}

      {/* Sidebar */}
      <aside
        className={`fixed lg:static inset-y-0 left-0 z-40 w-64 shrink-0 bg-white border-r border-slate-200 flex flex-col transition-transform duration-200 ${
          sidebarOpen ? 'translate-x-0' : '-translate-x-full lg:translate-x-0'
        }`}
      >
        <div className="h-16 px-4 flex items-center justify-between border-b border-slate-200">
          <div className="flex items-center gap-2.5">
            <div className="w-9 h-9 rounded-lg bg-[#0B3D91] text-white flex items-center justify-center font-bold text-sm shadow-sm">
              <Landmark className="w-5 h-5" />
            </div>
            <div className="leading-tight">
              <div className="font-bold text-sm text-[#0B3D91]">NTU ASSET</div>
              <div className="text-[11px] text-slate-500">QĐ 686/QĐ-ĐHNT (2026)</div>
            </div>
          </div>
          <button
            type="button"
            aria-label="Đóng menu điều hướng"
            className="lg:hidden p-1.5 text-slate-500 hover:text-slate-800"
            onClick={() => setSidebarOpen(false)}
          >
            <X className="w-5 h-5" />
          </button>
        </div>

        <nav className="flex-1 p-3 space-y-5 overflow-y-auto">
          <div>
            <div className="px-3 mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-slate-400">
              Quản lý Tài sản (QĐ 686)
            </div>
            <div className="space-y-1">
              <NavLink to="/" end className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <LayoutDashboard className="w-4 h-4" />
                Tổng quan hệ thống
              </NavLink>
              <NavLink to="/assets" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <PackageCheck className="w-4 h-4" />
                Hồ sơ Tài sản & Kho
              </NavLink>
              <NavLink to="/transfers" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <ArrowLeftRight className="w-4 h-4" />
                Điều chuyển & Tái cơ cấu
              </NavLink>
              <NavLink to="/disposals" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <Trash2 className="w-4 h-4" />
                Thanh lý & Mua sắm năm
              </NavLink>
              <NavLink to="/inventory" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <Boxes className="w-4 h-4" />
                Tiêu hao, Phần mềm & Định mức
              </NavLink>
              <NavLink to="/maintenance" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <Wrench className="w-4 h-4" />
                Bảo trì (01/BTBDSC) & Sự cố QR
              </NavLink>
              <NavLink to="/audit-qr" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <QrCode className="w-4 h-4" />
                Kiểm kê QR (01/01)
              </NavLink>
              <NavLink to="/operations" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <Activity className="w-4 h-4" />
                Nhật ký SD, Cổng & Cho thuê
              </NavLink>
              <NavLink to="/cong-khai" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <Globe className="w-4 h-4" />
                Công khai (01–04/CKTS)
              </NavLink>
              <NavLink to="/organization" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                <Building2 className="w-4 h-4" />
                Đơn vị & Địa điểm NTU
              </NavLink>
              {hasRole('INFRA_IT_ADMIN', 'RECTOR', 'FINANCE_STAFF', 'AUDITOR') && (
                <NavLink to="/audit-logs" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                  <FileSearch className="w-4 h-4" />
                  Nhật ký Audit Trail
                </NavLink>
              )}
            </div>
          </div>

          {hasRole('INFRA_IT_ADMIN', 'RECTOR') && (
            <div>
              <div className="px-3 mb-1.5 text-[11px] font-semibold uppercase tracking-wider text-slate-400">
                Quản trị hệ thống (/admin)
              </div>
              <div className="space-y-1">
                {hasRole('INFRA_IT_ADMIN') && (
                  <NavLink to="/admin/users" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                    <Users className="w-4 h-4" />
                    Quản lý Tài khoản & Quyền
                  </NavLink>
                )}
                <NavLink to="/admin/delegations" className={navLinkClass} onClick={() => setSidebarOpen(false)}>
                  <UserCheck className="w-4 h-4" />
                  Ủy quyền Phê duyệt (BGH)
                </NavLink>
              </div>
            </div>
          )}
        </nav>

        <div className="p-3 border-t border-slate-200 bg-slate-50/70">
          <div className="px-2 py-1.5 mb-2">
            <div className="text-xs font-semibold text-slate-800 truncate">{user?.fullName}</div>
            <div className="text-[11px] text-slate-500 truncate">
              {user?.employeeCode} · {user?.unitName}
            </div>
          </div>
          <button
            onClick={handleLogout}
            className="w-full flex items-center justify-center gap-2 px-3 py-2 text-xs font-medium text-rose-700 bg-rose-50 hover:bg-rose-100 rounded-lg transition-colors cursor-pointer"
          >
            <LogOut className="w-3.5 h-3.5" />
            Đăng xuất
          </button>
        </div>
      </aside>

      {/* Main Content */}
      <div className="flex-1 flex flex-col min-w-0">
        <header className="min-h-16 py-2 bg-white border-b border-slate-200 px-4 lg:px-6 flex items-center justify-between gap-4 sticky top-0 z-20">
          <div className="flex items-center gap-3 min-w-0">
            <button
              type="button"
              aria-label="Mở menu điều hướng"
              className="lg:hidden p-2 rounded-lg text-slate-600 hover:bg-slate-100 shrink-0"
              onClick={() => setSidebarOpen(true)}
            >
              <Menu className="w-5 h-5" />
            </button>
            <div className="hidden sm:flex items-center gap-2 text-xs text-slate-500 min-w-0">
              <ShieldCheck className="w-4 h-4 text-[#0D9488] shrink-0" />
              <span className="truncate">Cổng Quản lý Tài sản công nội bộ — Trường Đại học Nha Trang</span>
            </div>
          </div>

          <div className="flex items-center gap-2 flex-wrap justify-end shrink-0">
            {user?.activeRoles.map((role) => (
              <span
                key={role}
                className={`inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold rounded-full border ${ROLE_LABELS[role]?.color ?? 'bg-slate-100 text-slate-700'}`}
              >
                {ROLE_LABELS[role]?.short ?? role}
              </span>
            ))}
          </div>
        </header>

        <main className="flex-1 p-4 lg:p-6 max-w-[1440px] w-full mx-auto min-w-0">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
