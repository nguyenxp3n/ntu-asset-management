import React, { useEffect, useMemo, useState } from 'react';
import {
  AlertTriangle,
  CheckCircle2,
  ClipboardCheck,
  FileDown,
  Pencil,
  Plus,
  QrCode,
  Search,
  Trash2,
  XCircle,
} from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { AUDIT_RESULT_VI, AUDIT_SESSION_STATUS_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { QrScannerBox } from '../components/QrScannerBox';
import { Modal } from '../components/DetailModal';
import type { OrganizationUnit } from '../types/api';

interface AuditSessionSummary {
  id: string;
  sessionCode: string;
  title: string;
  sessionType: string;
  cutoffTimestamp: string;
  scopeUnitName: string;
  status: string;
  totalItems: number;
  matchedCount: number;
  wrongLocationCount: number;
  brokenCount: number;
  missingCount: number;
  surplusCount: number;
  pendingCount: number;
}

interface AuditItem {
  id: string;
  assetCode: string;
  assetName: string;
  expectedLocationName?: string;
  actualLocationName?: string;
  result: string;
  adjustmentStatus: string;
  scannedAt?: string;
  note?: string;
}

interface AuditSessionDetail {
  summary: AuditSessionSummary;
  items: AuditItem[];
}

interface BulkUpdateAuditItemsResult {
  updatedCount: number;
  detail: AuditSessionDetail;
}

function formatDateVi(iso?: string): string {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return iso.slice(0, 10);
  return d.toLocaleDateString('vi-VN', { day: '2-digit', month: '2-digit', year: 'numeric' });
}

export function AuditQrPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const canReconcile = hasRole('INFRA_IT_ADMIN', 'FINANCE_STAFF', 'RECTOR');
  const canCloseSession = hasRole('INFRA_IT_ADMIN', 'RECTOR');
  const canScanAudit = hasRole('INFRA_IT_ADMIN', 'FINANCE_STAFF', 'LAB_COORD', 'UNIT_MANAGER', 'ASSET_TECHNICIAN');

  const [sessions, setSessions] = useState<AuditSessionSummary[]>([]);
  const [active, setActive] = useState<AuditSessionDetail | null>(null);
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [title, setTitle] = useState('Kiểm kê định kỳ tài sản công 0h00 ngày 01/01/2027');
  const [sessionType, setSessionType] = useState('ANNUAL_JAN01');
  const [scopeUnitId, setScopeUnitId] = useState('');
  const [scanMsg, setScanMsg] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Filter & bulk check state (chuẩn qlts.ntu.edu.vn)
  const [itemSearch, setItemSearch] = useState('');
  const [itemLocationFilter, setItemLocationFilter] = useState('');
  const [itemResultFilter, setItemResultFilter] = useState('');
  const [selectedIds, setSelectedIds] = useState<string[]>([]);
  const [bulkNote, setBulkNote] = useState('');
  const [bulkSaving, setBulkSaving] = useState(false);

  // Edit session modal
  const [editSession, setEditSession] = useState<AuditSessionSummary | null>(null);
  const [editTitle, setEditTitle] = useState('');
  const [editType, setEditType] = useState('ANNUAL_JAN01');
  const [editCutoff, setEditCutoff] = useState('');

  const loadSessions = async () => {
    try {
      const [sRes, uRes] = await Promise.all([
        api.get<AuditSessionSummary[]>('/audit-sessions'),
        api.get<OrganizationUnit[]>('/org-units'),
      ]);
      setSessions(sRes.data);
      setUnits(uRes.data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let activeFlag = true;
    Promise.all([
      api.get<AuditSessionSummary[]>('/audit-sessions'),
      api.get<OrganizationUnit[]>('/org-units'),
    ])
      .then(([sRes, uRes]) => {
        if (!activeFlag) return;
        setSessions(sRes.data);
        setUnits(uRes.data);
      })
      .catch((err) => {
        if (activeFlag) setError(extractApiError(err));
      });
    return () => {
      activeFlag = false;
    };
  }, []);

  const openSession = async (id: string) => {
    setError(null);
    try {
      const { data } = await api.get<AuditSessionDetail>(`/audit-sessions/${id}`);
      setActive((prev) => {
        if (prev?.summary.id !== id) {
          setSelectedIds([]);
          setItemSearch('');
          setItemLocationFilter('');
          setItemResultFilter('');
          setBulkNote('');
          setScanMsg(null);
        }
        return data;
      });
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<AuditSessionDetail>('/audit-sessions', {
        title,
        sessionType,
        cutoffTimestamp: new Date('2027-01-01T00:00:00+07:00').toISOString(),
        scopeUnitId: scopeUnitId || null,
      });
      setActive(data);
      setSelectedIds([]);
      setNotice(`Đã tạo đợt kiểm kê ${data.summary.sessionCode}.`);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEdit = (s: AuditSessionSummary) => {
    setEditSession(s);
    setEditTitle(s.title);
    setEditType(s.sessionType);
    setEditCutoff(s.cutoffTimestamp.slice(0, 10));
  };

  const handleUpdateSession = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editSession) return;
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.put<AuditSessionDetail>(`/audit-sessions/${editSession.id}`, {
        title: editTitle,
        sessionType: editType,
        cutoffTimestamp: new Date(`${editCutoff}T00:00:00+07:00`).toISOString(),
      });
      setEditSession(null);
      if (active?.summary.id === editSession.id) setActive(data);
      setNotice(`Đã cập nhật đợt kiểm kê ${editSession.sessionCode}.`);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteSession = async (s: AuditSessionSummary) => {
    if (!window.confirm(`Xác nhận xóa đợt kiểm kê ${s.sessionCode} (${s.title})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/audit-sessions/${s.id}`);
      if (active?.summary.id === s.id) {
        setActive(null);
        setSelectedIds([]);
      }
      setNotice(`Đã xóa đợt kiểm kê ${s.sessionCode}.`);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleScan = async (qrCode: string) => {
    if (!active) return;
    setError(null);
    try {
      const { data } = await api.post(`/audit-sessions/${active.summary.id}/scan`, { qrCode });
      setScanMsg(data.message);
      await openSession(active.summary.id);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleReconcile = async () => {
    if (!active) return;
    setError(null);
    try {
      const { data } = await api.post<AuditSessionDetail>(`/audit-sessions/${active.summary.id}/reconcile`);
      setActive(data);
      setSelectedIds([]);
      setNotice(`Đã chốt quét và đánh dấu thiếu cho đợt ${data.summary.sessionCode}.`);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleApproveAdjustment = async (itemId: string) => {
    if (!active) return;
    setError(null);
    try {
      await api.post(`/audit-sessions/${active.summary.id}/items/${itemId}/approve`);
      await openSession(active.summary.id);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCloseSession = async () => {
    if (!active) return;
    if (!window.confirm(`Xác nhận chốt sổ và đóng đợt kiểm kê ${active.summary.sessionCode}? Sau khi đóng sẽ không thể chỉnh sửa hoặc quét thêm.`)) return;
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<AuditSessionDetail>(`/audit-sessions/${active.summary.id}/close`);
      setActive(data);
      setSelectedIds([]);
      setNotice(`Đã chốt sổ và đóng đợt kiểm kê ${data.summary.sessionCode}.`);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleExportPdf = async (s: AuditSessionSummary) => {
    setError(null);
    try {
      const res = await api.get(`/audit-sessions/${s.id}/pdf`, { responseType: 'blob' });
      const url = window.URL.createObjectURL(new Blob([res.data], { type: 'application/pdf' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = `BienBanKiemKe_${s.sessionCode}.pdf`;
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleExportExcel = async (s: AuditSessionSummary) => {
    try {
      const res = await api.get(`/audit-sessions/${s.id}/excel`, { responseType: 'blob' });
      const url = window.URL.createObjectURL(
        new Blob([res.data], { type: 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet' })
      );
      const a = document.createElement('a');
      a.href = url;
      a.download = `BaoCaoKiemKe_KHTC_${s.sessionCode}.xlsx`;
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const locationOptions = useMemo(() => {
    if (!active) return [];
    const set = new Set<string>();
    for (const it of active.items) {
      if (it.expectedLocationName) set.add(it.expectedLocationName);
    }
    return Array.from(set).sort((a, b) => a.localeCompare(b, 'vi'));
  }, [active]);

  const filteredItems = useMemo(() => {
    if (!active) return [];
    const q = itemSearch.trim().toLowerCase();
    return active.items.filter((it) => {
      if (itemResultFilter && it.result !== itemResultFilter) return false;
      if (itemLocationFilter && (it.expectedLocationName ?? '') !== itemLocationFilter) return false;
      if (q) {
        const hay = `${it.assetCode} ${it.assetName} ${it.expectedLocationName ?? ''} ${it.note ?? ''}`.toLowerCase();
        if (!hay.includes(q)) return false;
      }
      return true;
    });
  }, [active, itemSearch, itemLocationFilter, itemResultFilter]);

  const visibleIds = useMemo(() => filteredItems.map((i) => i.id), [filteredItems]);
  const selectedSet = useMemo(() => new Set(selectedIds), [selectedIds]);
  const allVisibleSelected = visibleIds.length > 0 && visibleIds.every((id) => selectedSet.has(id));
  const someVisibleSelected = visibleIds.some((id) => selectedSet.has(id));

  const toggleSelectAllVisible = () => {
    if (allVisibleSelected) {
      const visibleSet = new Set(visibleIds);
      setSelectedIds((prev) => prev.filter((id) => !visibleSet.has(id)));
    } else {
      setSelectedIds((prev) => Array.from(new Set([...prev, ...visibleIds])));
    }
  };

  const toggleRow = (id: string) => {
    setSelectedIds((prev) => (prev.includes(id) ? prev.filter((x) => x !== id) : [...prev, id]));
  };

  const handleBulkUpdate = async (result: 'MATCHED' | 'BROKEN' | 'MISSING') => {
    if (!active || selectedIds.length === 0) return;
    setError(null);
    setNotice(null);
    setBulkSaving(true);
    try {
      const { data } = await api.post<BulkUpdateAuditItemsResult>(
        `/audit-sessions/${active.summary.id}/bulk-update`,
        {
          itemIds: selectedIds,
          result,
          note: bulkNote.trim() || null,
        }
      );
      setActive(data.detail);
      setSelectedIds([]);
      setBulkNote('');
      const label = result === 'MATCHED' ? 'Có (Khớp sổ)' : result === 'BROKEN' ? 'Hư hỏng' : 'Thiếu so với sổ';
      setNotice(`Đã cập nhật hàng loạt ${data.updatedCount} dòng tài sản sang trạng thái "${label}".`);
      await loadSessions();
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setBulkSaving(false);
    }
  };

  const sessionLocked = active?.summary.status === 'CLOSED';
  const canMutateItems = canScanAudit && !sessionLocked;
  const pendingApprovalCount = active
    ? active.items.filter((i) => i.adjustmentStatus === 'PENDING_APPROVAL').length
    : 0;
  const activeChecked = active ? Math.max(0, active.summary.totalItems - active.summary.pendingCount) : 0;
  const activePercent = active && active.summary.totalItems > 0
    ? Math.round((activeChecked / active.summary.totalItems) * 100)
    : 0;

  return (
    <div className="space-y-5">
      <div>
        <h1 className="text-xl font-bold text-slate-900 flex items-center gap-2">
          <QrCode className="w-5 h-5 text-[#0B3D91]" />
          Kiểm kê Tài sản bằng QR & Hàng loạt (Điều 34 QĐ 686)
        </h1>
        <p className="text-sm text-slate-500 mt-0.5">
          Chụp Snapshot sổ sách ➔ Quét QR hoặc tích chọn hàng loạt (Có / Hư hỏng / Thiếu) ➔ Đối chiếu chênh lệch (BR-13) & Xuất Biên bản PDF.
        </p>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {isAdmin && (
        <form onSubmit={handleCreate} className="bg-white rounded-xl border border-slate-200 p-4 grid grid-cols-1 md:grid-cols-5 gap-3 items-end">
          <div className="md:col-span-2">
            <label className="block text-xs font-semibold text-slate-600 mb-1">Tên đợt kiểm kê</label>
            <input required value={title} onChange={(e) => setTitle(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">Loại đợt</label>
            <select value={sessionType} onChange={(e) => setSessionType(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
              <option value="ANNUAL_JAN01">Định kỳ 0h00 01/01</option>
              <option value="ADHOC">Đột xuất</option>
              <option value="ORG_RESTRUCTURING">Bàn giao Tái cơ cấu ĐV</option>
            </select>
          </div>
          <div>
            <label className="block text-xs font-semibold text-slate-600 mb-1">Phạm vi</label>
            <select value={scopeUnitId} onChange={(e) => setScopeUnitId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
              <option value="">Toàn Trường ĐHNT</option>
              {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
            </select>
          </div>
          <button type="submit" className="px-4 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-1.5 cursor-pointer whitespace-nowrap">
            <Plus className="w-4 h-4" /> Tạo đợt kiểm kê
          </button>
        </form>
      )}

      {/* Danh sách đợt */}
      <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
        {sessions.map((s) => {
          const checkedCount = Math.max(0, s.totalItems - s.pendingCount);
          const pct = s.totalItems > 0 ? Math.round((checkedCount / s.totalItems) * 100) : 0;
          return (
            <div
              key={s.id}
              onClick={() => void openSession(s.id)}
              className={`p-4 rounded-xl border bg-white cursor-pointer transition-all ${
                active?.summary.id === s.id ? 'border-[#0B3D91] ring-2 ring-[#0B3D91]/15' : 'border-slate-200 hover:border-slate-300'
              }`}
            >
              <div className="flex items-center justify-between text-xs gap-2">
                <span className="font-mono font-bold text-[#0B3D91]">{s.sessionCode}</span>
                <div className="flex items-center gap-1">
                  <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 rounded-full bg-slate-100 border border-slate-200 font-semibold">{viEnum(s.status, AUDIT_SESSION_STATUS_VI)}</span>
                  {isAdmin && s.status !== 'CLOSED' && (
                    <button onClick={(e) => { e.stopPropagation(); openEdit(s); }} title="Sửa đợt kiểm kê" className="p-1 text-slate-500 hover:text-amber-700 hover:bg-amber-50 rounded cursor-pointer"><Pencil className="w-3.5 h-3.5" /></button>
                  )}
                  {isAdmin && s.status === 'IN_PROGRESS' && (
                    <button onClick={(e) => { e.stopPropagation(); void handleDeleteSession(s); }} title="Xóa đợt kiểm kê" className="p-1 text-slate-500 hover:text-rose-700 hover:bg-rose-50 rounded cursor-pointer"><Trash2 className="w-3.5 h-3.5" /></button>
                  )}
                </div>
              </div>
              <div className="font-semibold text-sm text-slate-900 mt-1">{s.title}</div>
              <div className="flex items-center justify-between gap-2 text-xs text-slate-500 mt-1">
                <span className="truncate">{s.scopeUnitName}</span>
                <span className="tabular-nums whitespace-nowrap shrink-0">Mốc: {formatDateVi(s.cutoffTimestamp)}</span>
              </div>

              {/* Tiến độ x/y chuẩn qlts.ntu.edu.vn */}
              <div className="mt-2.5 space-y-1">
                <div className="flex items-center justify-between text-[11px] font-semibold">
                  <span className="text-slate-600">Tiến độ kiểm kê</span>
                  <span className="tabular-nums text-[#0B3D91]">{checkedCount}/{s.totalItems} ({pct}%)</span>
                </div>
                <div className="h-1.5 w-full rounded-full bg-slate-100 overflow-hidden">
                  <div
                    className={`h-full rounded-full transition-all ${pct === 100 ? 'bg-emerald-500' : 'bg-[#0B3D91]'}`}
                    style={{ width: `${pct}%` }}
                  />
                </div>
              </div>

              <div className="mt-2.5 flex flex-wrap gap-1.5 text-[11px] font-semibold">
                <span className="inline-flex items-center whitespace-nowrap tabular-nums px-2 py-0.5 bg-emerald-50 text-emerald-700 rounded">Khớp: {s.matchedCount}</span>
                <span className="inline-flex items-center whitespace-nowrap tabular-nums px-2 py-0.5 bg-orange-50 text-orange-700 rounded">Hỏng: {s.brokenCount}</span>
                <span className="inline-flex items-center whitespace-nowrap tabular-nums px-2 py-0.5 bg-rose-50 text-rose-700 rounded">Thiếu: {s.missingCount}</span>
                <span className="inline-flex items-center whitespace-nowrap tabular-nums px-2 py-0.5 bg-amber-50 text-amber-800 rounded">Thừa: {s.surplusCount}</span>
              </div>
            </div>
          );
        })}
      </div>

      {/* Chi tiết & Quét QR / Kiểm kê hàng loạt */}
      {active && (
        <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
          <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3 border-b pb-3">
            <div className="space-y-1">
              <h2 className="text-base font-bold text-slate-900 flex items-center gap-2 flex-wrap">
                <ClipboardCheck className="w-5 h-5 text-[#0D9488] shrink-0" />
                <span>{active.summary.title} ({active.summary.sessionCode})</span>
                <span className="inline-flex items-center whitespace-nowrap tabular-nums px-2.5 py-0.5 rounded-full text-xs font-bold bg-blue-50 text-[#0B3D91] border border-blue-200">
                  SL đã kiểm: {activeChecked}/{active.summary.totalItems} ({activePercent}%)
                </span>
              </h2>
              <div className="text-xs text-slate-500 tabular-nums">
                Mốc: <strong>{formatDateVi(active.summary.cutoffTimestamp)}</strong> · Khớp: <strong className="text-emerald-700">{active.summary.matchedCount}</strong> · Sai phòng: <strong>{active.summary.wrongLocationCount}</strong> · Hư hỏng: <strong className="text-orange-700">{active.summary.brokenCount}</strong> · Thiếu: <strong className="text-rose-700">{active.summary.missingCount}</strong> · Thừa: <strong className="text-amber-700">{active.summary.surplusCount}</strong> · Chưa kiểm: <strong>{active.summary.pendingCount}</strong>
              </div>
            </div>
            <div className="flex flex-wrap gap-2 shrink-0">
              {canReconcile && active.summary.status === 'IN_PROGRESS' && (
                <button onClick={() => void handleReconcile()} className="px-3 py-1.5 text-xs font-semibold bg-amber-600 text-white rounded-lg cursor-pointer whitespace-nowrap">
                  Chốt quét & Đánh dấu thiếu
                </button>
              )}
              {canCloseSession && active.summary.status === 'RECONCILING' && (
                <button
                  onClick={() => void handleCloseSession()}
                  disabled={pendingApprovalCount > 0}
                  title={
                    pendingApprovalCount > 0
                      ? `Còn ${pendingApprovalCount} mục chênh lệch chờ duyệt (BR-13), không thể chốt sổ.`
                      : 'Chốt sổ và đóng đợt kiểm kê'
                  }
                  className="px-3 py-1.5 text-xs font-semibold bg-purple-700 hover:bg-purple-800 disabled:opacity-50 disabled:cursor-not-allowed text-white rounded-lg cursor-pointer whitespace-nowrap"
                >
                  Chốt sổ / Đóng đợt kiểm kê
                </button>
              )}
              <button onClick={() => void handleExportExcel(active.summary)} className="px-3 py-1.5 text-xs font-semibold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer whitespace-nowrap">
                <FileDown className="w-3.5 h-3.5" /> Xuất Excel KHTC
              </button>
              <button onClick={() => void handleExportPdf(active.summary)} className="px-3 py-1.5 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg inline-flex items-center gap-1 cursor-pointer whitespace-nowrap">
                <FileDown className="w-3.5 h-3.5" /> Xuất Biên bản PDF
              </button>
            </div>
          </div>

          {canCloseSession && active.summary.status === 'RECONCILING' && pendingApprovalCount > 0 && (
            <div className="p-2.5 rounded-lg bg-amber-50 border border-amber-200 text-xs text-amber-800">
              Còn <strong>{pendingApprovalCount}</strong> dòng chênh lệch (Thừa/Thiếu) đang chờ duyệt ghi tăng/giảm (BR-13). Cần duyệt hết trước khi <strong>Chốt sổ / Đóng đợt kiểm kê</strong>.
            </div>
          )}

          {canMutateItems && (
            <div className="p-4 rounded-xl bg-slate-50 border border-slate-200 space-y-2">
              <div className="text-xs font-semibold text-slate-700">Quét mã QR tài sản (Thử nhập <code>NTU-QR-NTU-IT-2024-010</code> hoặc mã lạ bất kỳ để test Tài sản thừa):</div>
              <QrScannerBox onScan={(qr) => void handleScan(qr)} />
              {scanMsg && <div className="text-xs font-semibold text-emerald-700 bg-emerald-50 p-2 rounded-lg">{scanMsg}</div>}
            </div>
          )}

          {/* Bộ lọc trong đợt kiểm kê */}
          <div className="grid grid-cols-1 md:grid-cols-4 gap-2.5 items-end bg-slate-50/70 p-3 rounded-xl border border-slate-200">
            <div className="md:col-span-2">
              <label className="block text-[11px] font-semibold text-slate-600 mb-1">Tìm trong đợt kiểm kê</label>
              <div className="relative">
                <Search className="w-3.5 h-3.5 text-slate-400 absolute left-2.5 top-1/2 -translate-y-1/2" />
                <input
                  value={itemSearch}
                  onChange={(e) => setItemSearch(e.target.value)}
                  placeholder="Mã TS, tên tài sản, phòng hoặc ghi chú..."
                  className="w-full pl-8 pr-3 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
                />
              </div>
            </div>
            <div>
              <label className="block text-[11px] font-semibold text-slate-600 mb-1">Vị trí sổ sách</label>
              <select
                value={itemLocationFilter}
                onChange={(e) => setItemLocationFilter(e.target.value)}
                className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
              >
                <option value="">-- Tất cả vị trí --</option>
                {locationOptions.map((loc) => (
                  <option key={loc} value={loc}>{loc}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-[11px] font-semibold text-slate-600 mb-1">Kết quả kiểm kê</label>
              <select
                value={itemResultFilter}
                onChange={(e) => setItemResultFilter(e.target.value)}
                className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
              >
                <option value="">-- Tất cả kết quả --</option>
                {Object.entries(AUDIT_RESULT_VI).map(([k, v]) => (
                  <option key={k} value={k}>{v}</option>
                ))}
              </select>
            </div>
          </div>

          {/* Thanh thao tác kiểm kê hàng loạt (Bulk Check) */}
          {canMutateItems && (
            <div className={`p-3 rounded-xl border flex flex-col lg:flex-row lg:items-center gap-2.5 transition-colors ${
              selectedIds.length > 0 ? 'bg-blue-50/70 border-[#0B3D91]/30' : 'bg-slate-50/50 border-slate-200'
            }`}>
              <div className="flex items-center gap-2 text-xs shrink-0">
                <span className="font-semibold text-slate-700">Kiểm kê hàng loạt:</span>
                <span className={`inline-flex items-center whitespace-nowrap tabular-nums px-2 py-0.5 rounded-full font-bold ${
                  selectedIds.length > 0 ? 'bg-[#0B3D91] text-white' : 'bg-slate-200 text-slate-600'
                }`}>
                  Đã chọn {selectedIds.length} dòng
                </span>
                {selectedIds.length > 0 && (
                  <button
                    type="button"
                    onClick={() => setSelectedIds([])}
                    className="text-[11px] font-semibold text-slate-600 hover:text-slate-900 underline cursor-pointer whitespace-nowrap"
                  >
                    Bỏ chọn
                  </button>
                )}
              </div>

              <input
                value={bulkNote}
                onChange={(e) => setBulkNote(e.target.value)}
                placeholder="Ghi chú kiểm kê (tùy chọn, áp dụng cho các dòng đang chọn)..."
                className="flex-1 min-w-[200px] px-3 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
              />

              <div className="flex flex-wrap items-center gap-1.5 shrink-0">
                <button
                  type="button"
                  disabled={selectedIds.length === 0 || bulkSaving}
                  onClick={() => void handleBulkUpdate('MATCHED')}
                  className="px-2.5 py-1.5 text-xs font-semibold rounded-lg bg-emerald-600 hover:bg-emerald-700 text-white inline-flex items-center gap-1 disabled:opacity-45 cursor-pointer whitespace-nowrap"
                >
                  <CheckCircle2 className="w-3.5 h-3.5" /> Đánh dấu: Có
                </button>
                <button
                  type="button"
                  disabled={selectedIds.length === 0 || bulkSaving}
                  onClick={() => void handleBulkUpdate('BROKEN')}
                  className="px-2.5 py-1.5 text-xs font-semibold rounded-lg bg-orange-600 hover:bg-orange-700 text-white inline-flex items-center gap-1 disabled:opacity-45 cursor-pointer whitespace-nowrap"
                >
                  <AlertTriangle className="w-3.5 h-3.5" /> Hư hỏng
                </button>
                <button
                  type="button"
                  disabled={selectedIds.length === 0 || bulkSaving}
                  onClick={() => void handleBulkUpdate('MISSING')}
                  className="px-2.5 py-1.5 text-xs font-semibold rounded-lg bg-rose-600 hover:bg-rose-700 text-white inline-flex items-center gap-1 disabled:opacity-45 cursor-pointer whitespace-nowrap"
                >
                  <XCircle className="w-3.5 h-3.5" /> Thiếu
                </button>
              </div>
            </div>
          )}

          <div className="overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  {canMutateItems && (
                    <th className="px-3 py-2.5 w-10 whitespace-nowrap">
                      <input
                        type="checkbox"
                        aria-label="Chọn tất cả dòng đang hiển thị"
                        checked={allVisibleSelected}
                        ref={(el) => {
                          if (el) el.indeterminate = !allVisibleSelected && someVisibleSelected;
                        }}
                        onChange={toggleSelectAllVisible}
                        className="rounded border-slate-300 cursor-pointer"
                      />
                    </th>
                  )}
                  <th className="px-3 py-2.5 whitespace-nowrap">Mã TS</th>
                  <th className="px-3 py-2.5 whitespace-nowrap">Tên tài sản</th>
                  <th className="px-3 py-2.5 whitespace-nowrap">Vị trí sổ sách</th>
                  <th className="px-3 py-2.5 whitespace-nowrap">Kết quả</th>
                  <th className="px-3 py-2.5 whitespace-nowrap">Ghi chú kiểm kê</th>
                  <th className="px-3 py-2.5 text-right whitespace-nowrap">Xử lý chênh lệch (BR-13)</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {filteredItems.map((it) => {
                  const checked = selectedSet.has(it.id);
                  return (
                    <tr key={it.id} className={checked ? 'bg-blue-50/50' : 'hover:bg-slate-50/70'}>
                      {canMutateItems && (
                        <td className="px-3 py-2.5 whitespace-nowrap">
                          <input
                            type="checkbox"
                            aria-label={`Chọn tài sản ${it.assetCode}`}
                            checked={checked}
                            onChange={() => toggleRow(it.id)}
                            className="rounded border-slate-300 cursor-pointer"
                          />
                        </td>
                      )}
                      <td className="px-3 py-2.5 font-mono text-xs font-semibold text-[#0B3D91] whitespace-nowrap">{it.assetCode}</td>
                      <td className="px-3 py-2.5 text-xs font-medium min-w-[200px]">{it.assetName}</td>
                      <td className="px-3 py-2.5 text-xs text-slate-500 whitespace-nowrap">{it.expectedLocationName ?? '—'}</td>
                      <td className="px-3 py-2.5 whitespace-nowrap">
                        <span className={`inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-bold rounded-full border ${
                          it.result === 'MATCHED' ? 'bg-emerald-50 text-emerald-700 border-emerald-200' :
                          it.result === 'BROKEN' ? 'bg-orange-50 text-orange-700 border-orange-200' :
                          it.result === 'MISSING' ? 'bg-rose-100 text-rose-700 border-rose-200' :
                          it.result === 'SURPLUS' ? 'bg-amber-100 text-amber-800 border-amber-200' :
                          it.result === 'WRONG_LOCATION' ? 'bg-indigo-50 text-indigo-700 border-indigo-200' :
                          'bg-slate-100 text-slate-600 border-slate-200'
                        }`}>
                          {viEnum(it.result, AUDIT_RESULT_VI)}
                        </span>
                      </td>
                      <td className="px-3 py-2.5 text-xs text-slate-600 min-w-[180px]">{it.note ?? '—'}</td>
                      <td className="px-3 py-2.5 text-right whitespace-nowrap">
                        {canReconcile && it.adjustmentStatus === 'PENDING_APPROVAL' && (
                          <button onClick={() => void handleApproveAdjustment(it.id)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer whitespace-nowrap">
                            <CheckCircle2 className="w-3.5 h-3.5" /> Duyệt Ghi tăng/giảm
                          </button>
                        )}
                        {it.adjustmentStatus === 'APPROVED_APPLIED' && (
                          <span className="inline-flex items-center whitespace-nowrap text-xs font-semibold text-emerald-700">Đã hạch toán</span>
                        )}
                      </td>
                    </tr>
                  );
                })}
                {filteredItems.length === 0 && (
                  <tr>
                    <td colSpan={canMutateItems ? 7 : 6} className="px-3 py-8 text-center text-xs text-slate-500">
                      Không có dòng tài sản nào khớp bộ lọc hiện tại.
                    </td>
                  </tr>
                )}
              </tbody>
            </table>
          </div>
          <div className="text-[11px] text-slate-500 tabular-nums">
            Hiển thị {filteredItems.length}/{active.items.length} dòng tài sản trong đợt kiểm kê.
          </div>
        </div>
      )}

      {editSession && (
        <Modal title={`Chỉnh sửa đợt kiểm kê: ${editSession.sessionCode}`} onClose={() => setEditSession(null)}>
          <form onSubmit={handleUpdateSession} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên đợt kiểm kê *</label>
              <input required value={editTitle} onChange={(e) => setEditTitle(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Loại đợt</label>
                <select value={editType} onChange={(e) => setEditType(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  <option value="ANNUAL_JAN01">Định kỳ 0h00 01/01</option>
                  <option value="ADHOC">Đột xuất</option>
                  <option value="ORG_RESTRUCTURING">Bàn giao Tái cơ cấu ĐV</option>
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày chốt mốc kiểm kê</label>
                <input type="date" required value={editCutoff} onChange={(e) => setEditCutoff(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditSession(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
