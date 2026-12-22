import React, { useCallback, useEffect, useRef, useState } from 'react';
import {
  Check,
  Copy,
  Download,
  Eye,
  FileSpreadsheet,
  KeyRound,
  Lock,
  Pencil,
  Plus,
  Search,
  Trash2,
  Unlock,
  Upload,
  UserPlus,
  X,
} from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { Modal } from '../components/DetailModal';
import {
  ALL_ROLES,
  ROLE_LABELS,
  type AdminUser,
  type BulkImportUsersResult,
  type CreateUserResult,
  type OrganizationUnit,
  type ResetPasswordResult,
  type SystemRole,
} from '../types/api';

export function AdminUsersPage() {
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [loading, setLoading] = useState(true);
  const [search, setSearch] = useState('');
  const [filterUnit, setFilterUnit] = useState('');
  const [filterRole, setFilterRole] = useState('');
  const [error, setError] = useState<string | null>(null);

  // Create modal
  const [showCreate, setShowCreate] = useState(false);
  const [empCode, setEmpCode] = useState('');
  const [fullName, setFullName] = useState('');
  const [email, setEmail] = useState('');
  const [unitId, setUnitId] = useState('');
  const [initialPassword, setInitialPassword] = useState('');
  const [mustChangePassword, setMustChangePassword] = useState(true);
  const [selectedRoles, setSelectedRoles] = useState<SystemRole[]>(['STAFF']);
  const [auditorFrom, setAuditorFrom] = useState('');
  const [auditorTo, setAuditorTo] = useState('');
  const [saving, setSaving] = useState(false);

  // Credential popup after Create / Reset
  const [credentialPopup, setCredentialPopup] = useState<{ code: string; name: string; password: string } | null>(null);
  const [copied, setCopied] = useState(false);

  // Import Excel modal
  const [showImport, setShowImport] = useState(false);
  const [importFile, setImportFile] = useState<File | null>(null);
  const [importResult, setImportResult] = useState<BulkImportUsersResult | null>(null);
  const [importing, setImporting] = useState(false);

  // Detail & Edit user modals
  const [detailUser, setDetailUser] = useState<AdminUser | null>(null);
  const [editingUser, setEditingUser] = useState<AdminUser | null>(null);
  const [editFullName, setEditFullName] = useState('');
  const [editEmail, setEditEmail] = useState('');
  const [editUnitId, setEditUnitId] = useState('');
  const [editRoles, setEditRoles] = useState<SystemRole[]>([]);
  const [editAuditorFrom, setEditAuditorFrom] = useState('');
  const [editAuditorTo, setEditAuditorTo] = useState('');

  const searchRef = useRef(search);

  const fetchUsersAndUnits = useCallback(
    async (searchQuery: string) => {
      const params: Record<string, string> = {};
      if (searchQuery.trim()) params.search = searchQuery.trim();
      if (filterUnit) params.unitId = filterUnit;
      if (filterRole) params.role = filterRole;

      const [uRes, orgRes] = await Promise.all([
        api.get<AdminUser[]>('/admin/users', { params }),
        api.get<OrganizationUnit[]>('/org-units'),
      ]);
      return { users: uRes.data, units: orgRes.data };
    },
    [filterUnit, filterRole]
  );

  const loadData = async () => {
    setLoading(true);
    setError(null);
    try {
      const { users: uData, units: orgData } = await fetchUsersAndUnits(search);
      setUsers(uData);
      setUnits(orgData);
      setUnitId((prev) => {
        if (prev || orgData.length === 0) return prev;
        const defaultUnit = orgData.find((x) => x.code === 'K_CNTT') ?? orgData[0];
        return defaultUnit.id;
      });
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    let active = true;
    fetchUsersAndUnits(searchRef.current)
      .then(({ users: uData, units: orgData }) => {
        if (!active) return;
        setUsers(uData);
        setUnits(orgData);
        setUnitId((prev) => {
          if (prev || orgData.length === 0) return prev;
          const defaultUnit = orgData.find((x) => x.code === 'K_CNTT') ?? orgData[0];
          return defaultUnit.id;
        });
        setError(null);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [fetchUsersAndUnits]);

  const toggleRole = (role: SystemRole) => {
    setSelectedRoles((prev) =>
      prev.includes(role) ? prev.filter((r) => r !== role) : [...prev, role]
    );
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (selectedRoles.length === 0) {
      setError('Phải chọn ít nhất 1 vai trò.');
      return;
    }
    setSaving(true);
    setError(null);
    try {
      const rolesPayload = selectedRoles.map((r) => ({
        roleCode: r,
        validFrom: r === 'AUDITOR' && auditorFrom ? new Date(auditorFrom).toISOString() : null,
        validTo: r === 'AUDITOR' && auditorTo ? new Date(`${auditorTo}T23:59:59Z`).toISOString() : null,
      }));
      const { data } = await api.post<CreateUserResult>('/admin/users', {
        employeeCode: empCode,
        fullName,
        email,
        unitId,
        initialPassword: initialPassword.trim() || null,
        mustChangePassword,
        roles: rolesPayload,
      });
      setShowCreate(false);
      setEmpCode('');
      setFullName('');
      setEmail('');
      setInitialPassword('');
      setSelectedRoles(['STAFF']);
      setAuditorFrom('');
      setAuditorTo('');
      setCredentialPopup({
        code: data.user.employeeCode,
        name: data.user.fullName,
        password: data.plainInitialPassword,
      });
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setSaving(false);
    }
  };

  const handleResetPassword = async (u: AdminUser) => {
    if (!window.confirm(`Đặt lại mật khẩu mới cho tài khoản ${u.employeeCode} (${u.fullName})?`)) return;
    try {
      const { data } = await api.post<ResetPasswordResult>(`/admin/users/${u.id}/reset-password`, {
        newPassword: null,
        mustChangePassword: true,
      });
      setCredentialPopup({
        code: data.employeeCode,
        name: u.fullName,
        password: data.plainNewPassword,
      });
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleToggleLock = async (u: AdminUser) => {
    const actionText = u.isActive ? 'KHÓA đăng nhập' : 'MỞ KHÓA';
    if (!window.confirm(`Xác nhận ${actionText} tài khoản ${u.employeeCode} (${u.fullName})?`)) return;
    try {
      await api.patch(`/admin/users/${u.id}/status`, { isActive: !u.isActive });
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openDetailUser = async (id: string) => {
    setError(null);
    try {
      const { data } = await api.get<AdminUser>(`/admin/users/${id}`);
      setDetailUser(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditUser = (u: AdminUser) => {
    setEditingUser(u);
    setEditFullName(u.fullName);
    setEditEmail(u.email);
    setEditUnitId(u.unitId);
    setEditRoles(u.roles.map((r) => r.roleCode));
    const aud = u.roles.find((r) => r.roleCode === 'AUDITOR');
    setEditAuditorFrom(aud?.validFrom ? aud.validFrom.slice(0, 10) : '');
    setEditAuditorTo(aud?.validTo ? aud.validTo.slice(0, 10) : '');
  };

  const toggleEditRole = (role: SystemRole) => {
    setEditRoles((prev) => (prev.includes(role) ? prev.filter((r) => r !== role) : [...prev, role]));
  };

  const handleUpdateUser = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editingUser) return;
    setError(null);
    try {
      const rolesPayload = editRoles.map((r) => ({
        roleCode: r,
        validFrom: r === 'AUDITOR' && editAuditorFrom ? new Date(editAuditorFrom).toISOString() : null,
        validTo: r === 'AUDITOR' && editAuditorTo ? new Date(`${editAuditorTo}T23:59:59Z`).toISOString() : null,
      }));
      await api.put(`/admin/users/${editingUser.id}`, {
        fullName: editFullName,
        email: editEmail,
        unitId: editUnitId,
        roles: rolesPayload,
      });
      setEditingUser(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteUser = async (u: AdminUser) => {
    if (!window.confirm(`Xác nhận XÓA tài khoản ${u.employeeCode} (${u.fullName})? Lưu ý: Tài khoản đã phát sinh giao dịch sẽ được bảo vệ không cho xóa cứng.`)) return;
    setError(null);
    try {
      await api.delete(`/admin/users/${u.id}`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDownloadTemplate = async () => {
    setError(null);
    try {
      const res = await api.get('/admin/users/import-template', { responseType: 'blob' });
      const url = window.URL.createObjectURL(new Blob([res.data]));
      const a = document.createElement('a');
      a.href = url;
      a.download = 'Mau_Nhap_TaiKhoan_NTU.xlsx';
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleImportExcel = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!importFile) return;
    setImporting(true);
    setError(null);
    try {
      const form = new FormData();
      form.append('file', importFile);
      const { data } = await api.post<BulkImportUsersResult>('/admin/users/import', form, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      setImportResult(data);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setImporting(false);
    }
  };

  const copyCredential = async (text: string) => {
    await navigator.clipboard.writeText(text);
    setCopied(true);
    setTimeout(() => setCopied(false), 1800);
  };

  return (
    <div className="space-y-5">
      {/* Header */}
      <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4">
        <div>
          <h1 className="text-xl font-bold text-slate-900">Quản lý Tài khoản & Phân quyền (/admin/users)</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Phòng HT&CNTT cấp phát tập trung MCB/MGV, mật khẩu ban đầu và phân quyền 8 vai trò QĐ 686.
          </p>
        </div>
        <div className="flex items-center gap-2">
          <button
            onClick={() => {
              setImportResult(null);
              setImportFile(null);
              setShowImport(true);
            }}
            className="px-3.5 py-2 text-sm font-medium text-slate-700 bg-white border border-slate-300 hover:bg-slate-50 rounded-lg flex items-center gap-2 cursor-pointer"
          >
            <FileSpreadsheet className="w-4 h-4 text-emerald-600" />
            Import Excel
          </button>
          <button
            onClick={() => setShowCreate(true)}
            className="px-4 py-2 text-sm font-semibold text-white bg-[#0B3D91] hover:bg-[#072A66] rounded-lg flex items-center gap-2 cursor-pointer shadow-xs"
          >
            <UserPlus className="w-4 h-4" />
            Tạo tài khoản mới
          </button>
        </div>
      </div>

      {error && (
        <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm flex items-center justify-between">
          <span>{error}</span>
          <button onClick={() => setError(null)} className="text-rose-500 hover:text-rose-800">
            <X className="w-4 h-4" />
          </button>
        </div>
      )}

      {/* Filters */}
      <div className="bg-white rounded-xl border border-slate-200 p-4 flex flex-col md:flex-row gap-3">
        <div className="relative flex-1">
          <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
          <input
            type="text"
            value={search}
            onChange={(e) => {
              setSearch(e.target.value);
              searchRef.current = e.target.value;
            }}
            onKeyDown={(e) => e.key === 'Enter' && void loadData()}
            placeholder="Tìm theo Mã CB/GV, Họ tên hoặc Email..."
            className="w-full pl-9 pr-3 py-2 text-sm border border-slate-300 rounded-lg focus:outline-none focus:border-[#0B3D91]"
          />
        </div>
        <select
          value={filterUnit}
          onChange={(e) => setFilterUnit(e.target.value)}
          className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
        >
          <option value="">Tất cả đơn vị</option>
          {units.map((u) => (
            <option key={u.id} value={u.id}>
              {u.code} — {u.name}
            </option>
          ))}
        </select>
        <select
          value={filterRole}
          onChange={(e) => setFilterRole(e.target.value)}
          className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
        >
          <option value="">Tất cả 8 vai trò</option>
          {ALL_ROLES.map((r) => (
            <option key={r} value={r}>
              {ROLE_LABELS[r].label}
            </option>
          ))}
        </select>
        <button
          onClick={() => void loadData()}
          className="px-4 py-2 text-sm font-medium bg-slate-900 text-white rounded-lg hover:bg-slate-800 cursor-pointer"
        >
          Tìm
        </button>
      </div>

      {/* Table */}
      <div className="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
        <div className="overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
              <tr>
                <th className="px-4 py-3">Mã CB/GV</th>
                <th className="px-4 py-3">Họ tên & Email</th>
                <th className="px-4 py-3">Đơn vị</th>
                <th className="px-4 py-3">Vai trò (QĐ 686)</th>
                <th className="px-4 py-3">Trạng thái</th>
                <th className="px-4 py-3 text-right">Thao tác</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {loading ? (
                <tr>
                  <td colSpan={6} className="px-4 py-8 text-center text-slate-400">
                    Đang tải danh sách tài khoản...
                  </td>
                </tr>
              ) : users.length === 0 ? (
                <tr>
                  <td colSpan={6} className="px-4 py-8 text-center text-slate-400">
                    Không tìm thấy tài khoản nào phù hợp.
                  </td>
                </tr>
              ) : (
                users.map((u) => (
                  <tr key={u.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{u.employeeCode}</td>
                    <td className="px-4 py-3 min-w-[200px]">
                      <div className="font-medium text-slate-900">{u.fullName}</div>
                      <div className="text-xs text-slate-500">{u.email}</div>
                    </td>
                    <td className="px-4 py-3 min-w-[160px]">
                      <div className="text-xs font-medium text-slate-700">{u.unitName}</div>
                      <div className="text-[11px] text-slate-400">{u.unitCode}</div>
                    </td>
                    <td className="px-4 py-3">
                      <div className="flex flex-wrap gap-1.5 min-w-[180px]">
                        {u.roles.map((r) => (
                          <span
                            key={r.id}
                            className={`inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold rounded-full border ${
                              r.isCurrentlyValid
                                ? ROLE_LABELS[r.roleCode]?.color
                                : 'bg-slate-100 text-slate-400 border-slate-200 line-through'
                            }`}
                            title={
                              r.validTo
                                ? `Hiệu lực đến ${new Date(r.validTo).toLocaleDateString('vi-VN')}`
                                : undefined
                            }
                          >
                            {ROLE_LABELS[r.roleCode]?.short ?? r.roleCode}
                            {r.validTo ? ` (đến ${new Date(r.validTo).toLocaleDateString('vi-VN')})` : ''}
                          </span>
                        ))}
                      </div>
                    </td>
                    <td className="px-4 py-3 whitespace-nowrap">
                      <div className="flex flex-col items-start gap-1">
                        <span
                          className={`inline-flex items-center whitespace-nowrap w-fit px-2.5 py-0.5 text-[11px] font-semibold rounded-full ${
                            u.isActive ? 'bg-emerald-50 text-emerald-700 border border-emerald-200' : 'bg-rose-50 text-rose-700 border border-rose-200'
                          }`}
                        >
                          {u.isActive ? 'Đang hoạt động' : 'Đã khóa'}
                        </span>
                        {u.mustChangePassword && (
                          <span className="text-[10px] text-amber-700 font-medium whitespace-nowrap">Chờ đổi MK lần đầu</span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button
                          onClick={() => void openDetailUser(u.id)}
                          title="Xem chi tiết tài khoản"
                          className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"
                        >
                          <Eye className="w-4 h-4" />
                        </button>
                        <button
                          onClick={() => openEditUser(u)}
                          title="Chỉnh sửa thông tin & vai trò"
                          className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"
                        >
                          <Pencil className="w-4 h-4" />
                        </button>
                        <button
                          onClick={() => void handleResetPassword(u)}
                          title="Đặt lại mật khẩu mới"
                          className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"
                        >
                          <KeyRound className="w-4 h-4" />
                        </button>
                        <button
                          onClick={() => void handleToggleLock(u)}
                          title={u.isActive ? 'Khóa tài khoản' : 'Mở khóa tài khoản'}
                          className={`p-1.5 rounded-lg cursor-pointer ${
                            u.isActive
                              ? 'text-slate-600 hover:text-rose-700 hover:bg-rose-50'
                              : 'text-emerald-600 hover:bg-emerald-50'
                          }`}
                        >
                          {u.isActive ? <Lock className="w-4 h-4" /> : <Unlock className="w-4 h-4" />}
                        </button>
                        <button
                          onClick={() => void handleDeleteUser(u)}
                          title="Xóa tài khoản chưa phát sinh giao dịch"
                          className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"
                        >
                          <Trash2 className="w-4 h-4" />
                        </button>
                      </div>
                    </td>
                  </tr>
                ))
              )}
            </tbody>
          </table>
        </div>
      </div>

      {/* Modal: Tạo tài khoản mới */}
      {showCreate && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-xl w-full max-h-[92vh] overflow-y-auto">
            <div className="px-6 py-4 border-b border-slate-200 flex items-center justify-between">
              <h2 className="text-lg font-bold text-slate-900">Tạo tài khoản mới</h2>
              <button onClick={() => setShowCreate(false)} className="p-1 text-slate-400 hover:text-slate-700">
                <X className="w-5 h-5" />
              </button>
            </div>
            <form onSubmit={handleCreate} className="p-6 space-y-4">
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Mã cán bộ / GV (MCB/MGV) *</label>
                  <input
                    required
                    value={empCode}
                    onChange={(e) => setEmpCode(e.target.value)}
                    placeholder="VD: GV015"
                    className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                  />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Email @ntu.edu.vn *</label>
                  <input
                    type="email"
                    required
                    value={email}
                    onChange={(e) => setEmail(e.target.value)}
                    placeholder="ten.ho@ntu.edu.vn"
                    className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                  />
                </div>
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Họ và tên *</label>
                <input
                  required
                  value={fullName}
                  onChange={(e) => setFullName(e.target.value)}
                  placeholder="VD: TS. Trần Minh Tuấn"
                  className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                />
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị công tác *</label>
                <select
                  required
                  value={unitId}
                  onChange={(e) => setUnitId(e.target.value)}
                  className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
                >
                  {units.map((u) => (
                    <option key={u.id} value={u.id}>
                      {u.code} — {u.name}
                    </option>
                  ))}
                </select>
              </div>

              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1.5">Gán Vai trò (8 vai trò QĐ 686) *</label>
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2">
                  {ALL_ROLES.map((r) => (
                    <label
                      key={r}
                      className={`flex items-center gap-2 p-2 rounded-lg border text-xs cursor-pointer ${
                        selectedRoles.includes(r)
                          ? 'border-[#0B3D91] bg-blue-50/50 text-[#0B3D91] font-semibold'
                          : 'border-slate-200 text-slate-700'
                      }`}
                    >
                      <input
                        type="checkbox"
                        checked={selectedRoles.includes(r)}
                        onChange={() => toggleRole(r)}
                      />
                      <span>{ROLE_LABELS[r].label}</span>
                    </label>
                  ))}
                </div>
              </div>

              {selectedRoles.includes('AUDITOR') && (
                <div className="p-3 rounded-lg bg-rose-50/60 border border-rose-200 grid grid-cols-2 gap-3">
                  <div>
                    <label className="block text-xs font-semibold text-rose-900 mb-1">Hiệu lực AUDITOR từ (BR-17)</label>
                    <input
                      type="date"
                      value={auditorFrom}
                      onChange={(e) => setAuditorFrom(e.target.value)}
                      className="w-full px-2.5 py-1.5 text-sm border border-rose-300 rounded-lg bg-white"
                    />
                  </div>
                  <div>
                    <label className="block text-xs font-semibold text-rose-900 mb-1">Hết hạn ngày</label>
                    <input
                      type="date"
                      value={auditorTo}
                      onChange={(e) => setAuditorTo(e.target.value)}
                      className="w-full px-2.5 py-1.5 text-sm border border-rose-300 rounded-lg bg-white"
                    />
                  </div>
                </div>
              )}

              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4 items-center">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">
                    Mật khẩu ban đầu (để trống = tự sinh)
                  </label>
                  <input
                    value={initialPassword}
                    onChange={(e) => setInitialPassword(e.target.value)}
                    placeholder="Tối thiểu 8 ký tự hoặc để trống"
                    className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                  />
                </div>
                <label className="flex items-center gap-2 text-xs text-slate-700 mt-4 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={mustChangePassword}
                    onChange={(e) => setMustChangePassword(e.target.checked)}
                  />
                  <span>Bắt buộc đổi mật khẩu khi đăng nhập lần đầu</span>
                </label>
              </div>

              <div className="flex justify-end gap-2 pt-2 border-t border-slate-200">
                <button
                  type="button"
                  onClick={() => setShowCreate(false)}
                  className="px-4 py-2 text-sm text-slate-600 hover:bg-slate-100 rounded-lg cursor-pointer"
                >
                  Hủy
                </button>
                <button
                  type="submit"
                  disabled={saving}
                  className="px-4 py-2 text-sm font-semibold text-white bg-[#0B3D91] hover:bg-[#072A66] rounded-lg flex items-center gap-1.5 cursor-pointer"
                >
                  <Plus className="w-4 h-4" />
                  {saving ? 'Đang tạo...' : 'Tạo tài khoản'}
                </button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Hiển thị mật khẩu vừa cấp */}
      {credentialPopup && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-md w-full p-6 space-y-4">
            <h3 className="text-lg font-bold text-slate-900">Thông tin đăng nhập vừa cấp</h3>
            <p className="text-xs text-slate-500">
              Vui lòng sao chép và gửi cho <strong>{credentialPopup.name}</strong>. Mật khẩu gốc không lưu dạng văn bản thuần trên hệ thống.
            </p>
            <div className="p-4 rounded-xl bg-slate-50 border border-slate-200 space-y-2 text-sm">
              <div>
                Tài khoản (MCB): <strong className="font-mono text-[#0B3D91]">{credentialPopup.code}</strong>
              </div>
              <div className="flex items-center justify-between gap-2">
                <span>
                  Mật khẩu tạm: <strong className="font-mono text-emerald-700">{credentialPopup.password}</strong>
                </span>
                <button
                  onClick={() => void copyCredential(`${credentialPopup.code} / ${credentialPopup.password}`)}
                  className="px-2.5 py-1 text-xs bg-white border border-slate-300 rounded-lg hover:bg-slate-100 flex items-center gap-1 cursor-pointer"
                >
                  {copied ? <Check className="w-3.5 h-3.5 text-emerald-600" /> : <Copy className="w-3.5 h-3.5" />}
                  {copied ? 'Đã copy' : 'Sao chép'}
                </button>
              </div>
            </div>
            <div className="flex justify-end">
              <button
                onClick={() => setCredentialPopup(null)}
                className="px-4 py-2 text-sm font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer"
              >
                Đóng
              </button>
            </div>
          </div>
        </div>
      )}

      {/* Modal: Bulk Import Excel */}
      {showImport && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-lg w-full p-6 space-y-4">
            <div className="flex items-center justify-between">
              <h3 className="text-lg font-bold text-slate-900">Nhập hàng loạt tài khoản từ Excel</h3>
              <button onClick={() => setShowImport(false)} className="text-slate-400 hover:text-slate-700">
                <X className="w-5 h-5" />
              </button>
            </div>

            <button
              type="button"
              onClick={() => void handleDownloadTemplate()}
              className="w-full py-2.5 px-4 rounded-lg border border-dashed border-[#0B3D91] text-[#0B3D91] bg-blue-50/40 hover:bg-blue-50 text-sm font-medium flex items-center justify-center gap-2 cursor-pointer"
            >
              <Download className="w-4 h-4" />
              Tải file Excel mẫu (Mau_Nhap_TaiKhoan_NTU.xlsx)
            </button>

            <form onSubmit={handleImportExcel} className="space-y-3">
              <input
                type="file"
                accept=".xlsx"
                required
                onChange={(e) => setImportFile(e.target.files?.[0] ?? null)}
                className="w-full text-sm text-slate-600 file:mr-3 file:py-2 file:px-3 file:rounded-lg file:border-0 file:bg-slate-100 file:font-semibold"
              />
              <button
                type="submit"
                disabled={importing || !importFile}
                className="w-full py-2.5 bg-emerald-600 hover:bg-emerald-700 disabled:opacity-50 text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-2 cursor-pointer"
              >
                <Upload className="w-4 h-4" />
                {importing ? 'Đang xử lý...' : 'Tải lên & Tạo tài khoản hàng loạt'}
              </button>
            </form>

            {importResult && (
              <div className="p-3.5 rounded-xl bg-slate-50 border border-slate-200 space-y-2 text-xs">
                <div className="font-semibold text-slate-800">
                  Kết quả: Thành công <span className="text-emerald-700">{importResult.createdCount}</span> /{' '}
                  {importResult.totalRows} dòng (Lỗi: <span className="text-rose-700">{importResult.failedCount}</span>)
                </div>
                {importResult.createdCredentials.length > 0 && (
                  <div className="max-h-32 overflow-y-auto space-y-1">
                    {importResult.createdCredentials.map((c) => (
                      <div key={c.employeeCode} className="font-mono text-emerald-800">
                        {c.employeeCode} ({c.fullName}) → MK: {c.temporaryPassword}
                      </div>
                    ))}
                  </div>
                )}
                {importResult.errors.length > 0 && (
                  <div className="max-h-28 overflow-y-auto space-y-1 text-rose-700">
                    {importResult.errors.map((e, idx) => (
                      <div key={idx}>
                        Dòng {e.rowNumber} ({e.employeeCode}): {e.error}
                      </div>
                    ))}
                  </div>
                )}
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Xem chi tiết tài khoản */}
      {detailUser && (
        <Modal
          title={`Chi tiết tài khoản: ${detailUser.employeeCode}`}
          subtitle={detailUser.fullName}
          onClose={() => setDetailUser(null)}
        >
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Mã CB/GV:</span><div className="font-mono font-bold text-[#0B3D91] mt-0.5">{detailUser.employeeCode}</div></div>
            <div><span className="text-slate-500">Email NTU:</span><div className="font-semibold mt-0.5">{detailUser.email}</div></div>
            <div><span className="text-slate-500">Đơn vị công tác:</span><div className="font-semibold mt-0.5">{detailUser.unitName} ({detailUser.unitCode})</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="font-semibold mt-0.5">{detailUser.isActive ? 'Đang hoạt động' : 'Đã khóa'}{detailUser.mustChangePassword ? ' · Chờ đổi MK lần đầu' : ''}</div></div>
            <div><span className="text-slate-500">Ngày tạo:</span><div className="mt-0.5">{new Date(detailUser.createdAt).toLocaleString('vi-VN')}</div></div>
            <div><span className="text-slate-500">Đăng nhập gần nhất:</span><div className="mt-0.5">{detailUser.lastLoginAt ? new Date(detailUser.lastLoginAt).toLocaleString('vi-VN') : 'Chưa đăng nhập'}</div></div>
          </div>
          <div>
            <div className="text-xs font-bold text-slate-700 mb-1.5">Vai trò được gán ({detailUser.roles.length})</div>
            <div className="flex flex-wrap gap-1.5">
              {detailUser.roles.map((r) => (
                <span key={r.id} className={`inline-flex items-center whitespace-nowrap px-2.5 py-1 text-xs font-semibold rounded-full border ${ROLE_LABELS[r.roleCode]?.color}`}>
                  {ROLE_LABELS[r.roleCode]?.label ?? r.roleCode}
                  {r.validTo ? ` (đến ${new Date(r.validTo).toLocaleDateString('vi-VN')})` : ''}
                </span>
              ))}
            </div>
          </div>
        </Modal>
      )}

      {/* Modal: Chỉnh sửa tài khoản */}
      {editingUser && (
        <Modal
          title={`Chỉnh sửa tài khoản: ${editingUser.employeeCode}`}
          subtitle="Cập nhật thông tin cá nhân, đơn vị công tác và phân quyền 8 vai trò QĐ 686"
          onClose={() => setEditingUser(null)}
        >
          <form onSubmit={handleUpdateUser} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Họ và tên *</label>
              <input required value={editFullName} onChange={(e) => setEditFullName(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Email NTU *</label>
                <input type="email" required value={editEmail} onChange={(e) => setEditEmail(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị công tác *</label>
                <select value={editUnitId} onChange={(e) => setEditUnitId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                  {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
                </select>
              </div>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1.5">Vai trò (chọn ít nhất 1)</label>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-1.5">
                {ALL_ROLES.map((r) => (
                  <label key={r} className={`flex items-center gap-2 p-2 rounded-lg border text-xs cursor-pointer ${editRoles.includes(r) ? 'bg-blue-50 border-[#0B3D91] text-[#0B3D91] font-semibold' : 'border-slate-200 text-slate-700'}`}>
                    <input type="checkbox" checked={editRoles.includes(r)} onChange={() => toggleEditRole(r)} />
                    <span>{ROLE_LABELS[r].label}</span>
                  </label>
                ))}
              </div>
            </div>
            {editRoles.includes('AUDITOR') && (
              <div className="grid grid-cols-2 gap-3 bg-rose-50/60 p-3 rounded-lg border border-rose-200">
                <div>
                  <label className="block text-xs font-semibold text-rose-800 mb-1">Thanh tra từ ngày</label>
                  <input type="date" value={editAuditorFrom} onChange={(e) => setEditAuditorFrom(e.target.value)} className="w-full px-2.5 py-1.5 text-xs border border-rose-300 rounded-lg bg-white" />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-rose-800 mb-1">Đến hết ngày</label>
                  <input type="date" value={editAuditorTo} onChange={(e) => setEditAuditorTo(e.target.value)} className="w-full px-2.5 py-1.5 text-xs border border-rose-300 rounded-lg bg-white" />
                </div>
              </div>
            )}
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditingUser(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" disabled={editRoles.length === 0} className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] disabled:opacity-50 rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
