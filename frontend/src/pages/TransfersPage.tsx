import React, { useEffect, useState } from 'react';
import {
  ArrowLeftRight,
  Building2,
  CheckCircle2,
  Download,
  Eye,
  Info,
  Lock,
  Pencil,
  Plus,
  Search,
  ShieldCheck,
  Trash2,
  Unlock,
  Upload,
  UserPlus,
} from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { WORKFLOW_STATUS_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { Modal } from '../components/DetailModal';
import {
  ROLE_LABELS,
  type AssetItem,
  type AssignableUserItem,
  type LocationItem,
  type OrganizationUnit,
  type SystemRole,
  type TransferRequestItem,
  type UnitAssetManagerItem,
} from '../types/api';

export function TransfersPage() {
  const { user, hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const canLockOrInterUnit = hasRole('INFRA_IT_ADMIN', 'UNIT_MANAGER', 'FINANCE_STAFF', 'RECTOR');
  const canCreate = hasRole('INFRA_IT_ADMIN', 'UNIT_MANAGER', 'FINANCE_STAFF', 'RECTOR', 'ASSET_TECHNICIAN');
  const canRestructure = hasRole('INFRA_IT_ADMIN', 'RECTOR');
  const canApproveTransfer =
    hasRole('RECTOR') ||
    Boolean(user?.activeDelegations?.some((d) => d.scope === 'TRANSFER' || d.scope === 'ALL'));
  const [tab, setTab] = useState<'transfers' | 'restructure'>('transfers');

  const [transfers, setTransfers] = useState<TransferRequestItem[]>([]);
  const [assets, setAssets] = useState<AssetItem[]>([]);
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [locations, setLocations] = useState<LocationItem[]>([]);
  const [assignableUsers, setAssignableUsers] = useState<AssignableUserItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Single transfer create form (KTV defaults to INTRA_UNIT only)
  const [assetId, setAssetId] = useState('');
  const [scope, setScope] = useState<'INTRA_UNIT' | 'INTER_UNIT'>(canLockOrInterUnit ? 'INTER_UNIT' : 'INTRA_UNIT');
  const [toUnitId, setToUnitId] = useState('');
  const [toLocationId, setToLocationId] = useState('');
  const [reason, setReason] = useState('');

  // Bulk Minute modal (Item B: HDSD mục 5 & 6)
  const [showBulkModal, setShowBulkModal] = useState(false);
  const [bulkIsAssign, setBulkIsAssign] = useState(false);
  const [bulkRequestNo, setBulkRequestNo] = useState('');
  const [bulkDate, setBulkDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [bulkUnitId, setBulkUnitId] = useState('');
  const [bulkLocId, setBulkLocId] = useState('');
  const [bulkUserId, setBulkUserId] = useState('');
  const [bulkReason, setBulkReason] = useState('');
  const [bulkSearch, setBulkSearch] = useState('');
  const [bulkSelectedIds, setBulkSelectedIds] = useState<Set<string>>(new Set());

  // Unit managers modal — (i) button
  const [showManagers, setShowManagers] = useState(false);
  const [managers, setManagers] = useState<UnitAssetManagerItem[]>([]);

  // Detail & Edit modals
  const [detailTr, setDetailTr] = useState<TransferRequestItem | null>(null);
  const [editTr, setEditTr] = useState<TransferRequestItem | null>(null);
  const [editToUnitId, setEditToUnitId] = useState('');
  const [editToLocId, setEditToLocId] = useState('');
  const [editToAssignedUserId, setEditToAssignedUserId] = useState('');
  const [editReason, setEditReason] = useState('');
  const [addItemAssetId, setAddItemAssetId] = useState('');

  // Restructure form (WF-10)
  const [srcUnitId, setSrcUnitId] = useState('');
  const [tgtUnitId, setTgtUnitId] = useState('');
  const [restructDecision, setRestructDecision] = useState('QD-100/ĐHNT');
  const [restructReason, setRestructReason] = useState('Sáp nhập / Tái cơ cấu đơn vị theo Điều 34.1');

  const loadData = async () => {
    try {
      const [tRes, aRes, uRes, lRes] = await Promise.all([
        api.get<TransferRequestItem[]>('/transfers'),
        api.get<AssetItem[]>('/assets'),
        api.get<OrganizationUnit[]>('/org-units'),
        api.get<LocationItem[]>('/locations'),
      ]);
      setTransfers(tRes.data);
      const eligible = aRes.data.filter((a) => a.status === 'IN_USE' || a.status === 'RECLAIMED' || a.status === 'LEASED_OR_JV');
      setAssets(eligible);
      setUnits(uRes.data);
      setLocations(lRes.data);
      if (!assetId && eligible.length > 0) setAssetId(eligible.find((a) => a.status === 'IN_USE')?.id ?? eligible[0].id);
      if (!toUnitId && uRes.data.length > 1) {
        setToUnitId(uRes.data.find((u) => u.code === 'K_KT')?.id ?? uRes.data[0].id);
        setBulkUnitId(user?.unitId ?? uRes.data.find((u) => u.code === 'K_CNTT')?.id ?? uRes.data[0].id);
        setSrcUnitId(uRes.data.find((u) => u.code === 'BM_HTTT')?.id ?? uRes.data[0].id);
        setTgtUnitId(uRes.data.find((u) => u.code === 'K_CNTT')?.id ?? uRes.data[1].id);
      }
      if (canCreate && assignableUsers.length === 0) {
        const usrRes = await api.get<AssignableUserItem[]>('/transfers/assignable-users');
        setAssignableUsers(usrRes.data);
      }
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<TransferRequestItem[]>('/transfers'),
      api.get<AssetItem[]>('/assets'),
      api.get<OrganizationUnit[]>('/org-units'),
      api.get<LocationItem[]>('/locations'),
      canCreate ? api.get<AssignableUserItem[]>('/transfers/assignable-users') : Promise.resolve({ data: [] as AssignableUserItem[] }),
    ])
      .then(([tRes, aRes, uRes, lRes, usrRes]) => {
        if (!active) return;
        setTransfers(tRes.data);
        const eligible = aRes.data.filter((a) => a.status === 'IN_USE' || a.status === 'RECLAIMED' || a.status === 'LEASED_OR_JV');
        setAssets(eligible);
        setUnits(uRes.data);
        setLocations(lRes.data);
        if (eligible.length > 0) setAssetId(eligible.find((a) => a.status === 'IN_USE')?.id ?? eligible[0].id);
        if (uRes.data.length > 1) {
          setToUnitId(uRes.data.find((u) => u.code === 'K_KT')?.id ?? uRes.data[0].id);
          setBulkUnitId(user?.unitId ?? uRes.data.find((u) => u.code === 'K_CNTT')?.id ?? uRes.data[0].id);
          setSrcUnitId(uRes.data.find((u) => u.code === 'BM_HTTT')?.id ?? uRes.data[0].id);
          setTgtUnitId(uRes.data.find((u) => u.code === 'K_CNTT')?.id ?? uRes.data[1].id);
        }
        if (canCreate) setAssignableUsers(usrRes.data);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, [canCreate, user?.unitId]);

  const openUnitManagers = async () => {
    setError(null);
    try {
      const { data } = await api.get<UnitAssetManagerItem[]>('/transfers/unit-managers');
      setManagers(data);
      setShowManagers(true);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openBulkModal = (isAssign: boolean) => {
    setBulkIsAssign(isAssign);
    setBulkRequestNo('');
    setBulkDate(new Date().toISOString().slice(0, 10));
    setBulkSelectedIds(new Set());
    setBulkSearch('');
    setBulkReason(isAssign ? 'Gán nhân sự sử dụng tài sản tại đơn vị' : 'Điều chuyển nội bộ giữa các bộ phận');
    setShowBulkModal(true);
  };

  const toggleBulkAsset = (id: string) => {
    setBulkSelectedIds((prev) => {
      const next = new Set(prev);
      if (next.has(id)) next.delete(id);
      else next.add(id);
      return next;
    });
  };

  const handleCreateBulkMinute = async (e: React.FormEvent) => {
    e.preventDefault();
    if (bulkSelectedIds.size === 0) {
      setError('Vui lòng tích chọn ít nhất 01 tài sản cho biên bản.');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<TransferRequestItem>('/transfers/bulk-minute', {
        requestNo: bulkRequestNo.trim() || null,
        minuteDate: bulkDate,
        toUnitId: bulkUnitId,
        toLocationId: bulkIsAssign ? null : (bulkLocId || null),
        toAssignedUserId: bulkUserId || null,
        isUserAssignment: bulkIsAssign,
        reason: bulkReason.trim(),
        assetIds: Array.from(bulkSelectedIds),
      });
      setShowBulkModal(false);
      setNotice(`Đã lập biên bản ${data.requestNo} (${data.itemCount ?? bulkSelectedIds.size} tài sản).`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCreateTransfer = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const selectedAsset = assets.find((a) => a.id === assetId);
      const effectiveToUnitId = scope === 'INTRA_UNIT' && selectedAsset ? selectedAsset.managingUnitId : toUnitId;
      await api.post('/transfers', {
        assetId,
        scope,
        toUnitId: effectiveToUnitId,
        toLocationId: toLocationId || null,
        reason,
        paymentAmount: 0,
      });
      setReason('');
      setNotice(
        scope === 'INTRA_UNIT'
          ? 'Đã hoàn tất điều chuyển nội bộ & tự động gửi thông báo tới Phòng HT&CNTT + Phòng Tài chính (Điều 26.3).'
          : 'Đã tạo phiếu điều chuyển liên đơn vị chờ Ban Giám hiệu phê duyệt.'
      );
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openDetail = async (id: string) => {
    try {
      const { data } = await api.get<TransferRequestItem>(`/transfers/${id}`);
      setDetailTr(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleToggleLock = async (t: TransferRequestItem) => {
    setError(null);
    try {
      const { data } = await api.post<TransferRequestItem>(`/transfers/${t.id}/lock?locked=${!t.isLocked}`);
      if (detailTr?.id === t.id) setDetailTr(data);
      setNotice(data.isLocked ? `Đã khóa cập nhật biên bản ${t.requestNo}.` : `Đã mở khóa biên bản ${t.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleUploadSignedMinute = async (t: TransferRequestItem, file: File) => {
    setError(null);
    const fd = new FormData();
    fd.append('file', file);
    try {
      const { data } = await api.post<TransferRequestItem>(`/transfers/${t.id}/signed-minute`, fd, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      if (detailTr?.id === t.id) setDetailTr(data);
      setNotice(`Đã đính kèm biên bản đã ký: ${data.signedMinuteFileName}`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDownloadSignedMinute = async (t: TransferRequestItem) => {
    try {
      const res = await api.get(`/transfers/${t.id}/signed-minute`, { responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = t.signedMinuteFileName ?? `BienBan_${t.requestNo}.pdf`;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteSignedMinute = async (t: TransferRequestItem) => {
    if (!window.confirm(`Xác nhận xóa biên bản đã ký "${t.signedMinuteFileName}"?`)) return;
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.delete<TransferRequestItem>(`/transfers/${t.id}/signed-minute`);
      if (detailTr?.id === t.id) setDetailTr(data);
      setNotice(`Đã xóa biên bản ký đính kèm của ${t.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleAddMinuteItem = async () => {
    if (!detailTr || !addItemAssetId) return;
    setError(null);
    try {
      const { data } = await api.post<TransferRequestItem>(`/transfers/${detailTr.id}/items`, {
        assetIds: [addItemAssetId],
      });
      setDetailTr(data);
      setAddItemAssetId('');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleRemoveMinuteItem = async (itemId: string) => {
    if (!detailTr) return;
    setError(null);
    try {
      const { data } = await api.delete<TransferRequestItem>(`/transfers/${detailTr.id}/items/${itemId}`);
      setDetailTr(data);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEdit = (t: TransferRequestItem) => {
    setEditTr(t);
    setEditToUnitId(t.toUnitId);
    setEditToLocId(t.toLocationId ?? '');
    setEditToAssignedUserId(t.toAssignedUserId ?? '');
    setEditReason(t.reason);
  };

  const handleUpdate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editTr) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/transfers/${editTr.id}`, {
        toUnitId: editToUnitId,
        toLocationId: editToLocId || null,
        toAssignedUserId: editToAssignedUserId || null,
        reason: editReason,
      });
      setEditTr(null);
      setNotice('Đã cập nhật phiếu điều chuyển.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDelete = async (t: TransferRequestItem) => {
    if (!window.confirm(`Hủy/xóa phiếu điều chuyển "${t.requestNo}"?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/transfers/${t.id}`);
      setNotice(`Đã hủy phiếu ${t.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleApprove = async (id: string) => {
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<TransferRequestItem>(`/transfers/${id}/approve`);
      setNotice(
        data.actedAsDelegateForId
          ? `Đã phê duyệt liên đơn vị (ký thay Hiệu trưởng theo ủy quyền BR-16) cho ${data.requestNo}.`
          : `Đã phê duyệt phiếu điều chuyển ${data.requestNo}.`
      );
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleConfirm = async (id: string) => {
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<TransferRequestItem>(`/transfers/${id}/confirm-handover`);
      setNotice(`Phòng HT&CNTT đã xác nhận bàn giao ${data.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleRestructure = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!window.confirm('Xác nhận chuyển giao hàng loạt toàn bộ tài sản sang đơn vị đích (WF-10)?')) return;
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<{ transferredAssetCount: number; sourceUnitName: string; targetUnitName: string }>(
        '/org-units/restructure',
        { sourceUnitId: srcUnitId, targetUnitId: tgtUnitId, decisionRefNo: restructDecision, reason: restructReason }
      );
      setNotice(`Đã chuyển giao ${data.transferredAssetCount} tài sản từ ${data.sourceUnitName} sang ${data.targetUnitName}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const bulkEligibleAssets = assets.filter((a) => {
    if (bulkUnitId && a.managingUnitId !== bulkUnitId) return false;
    if (a.isUnderLeaseOrJv || a.status === 'LEASED_OR_JV') return false;
    if (!bulkSearch.trim()) return true;
    const s = bulkSearch.trim().toLowerCase();
    return a.assetCode.toLowerCase().includes(s) || a.name.toLowerCase().includes(s);
  });

  return (
    <div className="space-y-5">
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-xl font-bold text-slate-900">Biên bản Điều chuyển Nội bộ, Liên ĐV & Gán nhân sự</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Chuẩn qlts.ntu.edu.vn (HDSD mục 5–6) & QĐ 686 (BR-05 giá trị thanh toán = 0 ₫, WF-04A/B, WF-10).
          </p>
        </div>
        <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
          <button onClick={() => setTab('transfers')} className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'transfers' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <ArrowLeftRight className="w-4 h-4 shrink-0" /> Biên bản điều chuyển ({transfers.length})
          </button>
          {canRestructure && (
            <button onClick={() => setTab('restructure')} className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'restructure' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
              <Building2 className="w-4 h-4 shrink-0" /> Tái cơ cấu ĐV (WF-10)
            </button>
          )}
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {tab === 'transfers' || !canRestructure ? (
        <div className="space-y-4">
          {/* NTU Quick Action Buttons (+ Điều chuyển nội bộ mới / + Gán nhân sự / (i) Nhân sự quản lý) */}
          <div className="flex flex-wrap items-center justify-between gap-2">
            <div className="flex flex-wrap items-center gap-2">
              {canCreate && (
                <>
                  <button
                    onClick={() => openBulkModal(false)}
                    className="px-3.5 py-2 text-xs font-semibold bg-[#0B3D91] hover:bg-[#072A66] text-white rounded-lg inline-flex items-center gap-1.5 whitespace-nowrap cursor-pointer"
                  >
                    <Plus className="w-4 h-4 shrink-0" /> Điều chuyển nội bộ mới (chọn nhiều TS)
                  </button>
                  <button
                    onClick={() => openBulkModal(true)}
                    className="px-3.5 py-2 text-xs font-semibold bg-teal-600 hover:bg-teal-700 text-white rounded-lg inline-flex items-center gap-1.5 whitespace-nowrap cursor-pointer"
                  >
                    <UserPlus className="w-4 h-4 shrink-0" /> Gán nhân sự sử dụng (hàng loạt)
                  </button>
                </>
              )}
              <button
                onClick={() => void openUnitManagers()}
                title="Xem nhân sự được cấp quyền quản lý tài sản của đơn vị"
                className="px-2.5 py-2 text-xs font-semibold bg-sky-50 hover:bg-sky-100 text-sky-700 border border-sky-200 rounded-lg inline-flex items-center gap-1 whitespace-nowrap cursor-pointer"
              >
                <Info className="w-4 h-4 shrink-0" /> Nhân sự QLTS đơn vị
              </button>
            </div>
          </div>

          {canCreate && (
            <form onSubmit={handleCreateTransfer} className="bg-white rounded-xl border border-slate-200 p-4 space-y-3">
              <div className="font-semibold text-xs text-slate-700 uppercase tracking-wide">Lập phiếu điều chuyển đơn lẻ (Liên đơn vị / Nội bộ — Giá trị thanh toán = 0 ₫)</div>
              <div className="grid grid-cols-1 md:grid-cols-4 gap-2.5">
                <select value={assetId} onChange={(e) => setAssetId(e.target.value)} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white md:col-span-2">
                  {assets.map((a) => (
                    <option key={a.id} value={a.id}>
                      {a.assetCode} — {a.name} ({a.managingUnitCode}){a.isUnderLeaseOrJv ? ' [ĐANG CHO THUÊ - BR-05]' : ''}
                    </option>
                  ))}
                </select>
                <select value={scope} onChange={(e) => setScope(e.target.value as 'INTRA_UNIT' | 'INTER_UNIT')} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  {canLockOrInterUnit && <option value="INTER_UNIT">Liên đơn vị (Hiệu trưởng duyệt)</option>}
                  <option value="INTRA_UNIT">Nội bộ đơn vị</option>
                </select>
                <select
                  value={scope === 'INTRA_UNIT' ? (assets.find((a) => a.id === assetId)?.managingUnitId ?? toUnitId) : toUnitId}
                  disabled={scope === 'INTRA_UNIT'}
                  onChange={(e) => setToUnitId(e.target.value)}
                  className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white disabled:bg-slate-100 disabled:text-slate-600"
                >
                  {units.map((u) => <option key={u.id} value={u.id}>{scope === 'INTRA_UNIT' ? 'Nội bộ: ' : 'Đích: '}{u.code} — {u.name}</option>)}
                </select>
              </div>
              <div className="grid grid-cols-1 md:grid-cols-4 gap-2.5">
                <select value={toLocationId} onChange={(e) => setToLocationId(e.target.value)} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  <option value="">-- Giữ / Chọn phòng nhận --</option>
                  {locations.map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}
                </select>
                <input required value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Lý do điều chuyển..." className="px-3 py-2 text-sm border border-slate-300 rounded-lg md:col-span-2" />
                <button type="submit" className="px-4 py-2 bg-slate-900 hover:bg-slate-800 text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-1.5 cursor-pointer whitespace-nowrap">
                  <Plus className="w-4 h-4 shrink-0" /> Lập phiếu
                </button>
              </div>
            </form>
          )}

          {/* Table matching qlts.ntu.edu.vn */}
          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-3.5 py-3">Số biên bản</th>
                  <th className="px-3.5 py-3">Ngày biên bản</th>
                  <th className="px-3.5 py-3">Đơn vị</th>
                  <th className="px-3.5 py-3 text-center">SL TS</th>
                  <th className="px-3.5 py-3">Người lập</th>
                  <th className="px-3.5 py-3 text-center">Khóa cập nhật</th>
                  <th className="px-3.5 py-3">Nội dung & Trạng thái</th>
                  <th className="px-3.5 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {transfers.length === 0 ? (
                  <tr><td colSpan={8} className="px-4 py-8 text-center text-slate-400">Chưa có biên bản điều chuyển nào.</td></tr>
                ) : (
                  transfers.map((t) => (
                    <tr key={t.id} className="hover:bg-slate-50/70 transition-colors">
                      <td className="px-3.5 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{t.requestNo}</td>
                      <td className="px-3.5 py-3 text-xs font-mono whitespace-nowrap tabular-nums text-slate-600">
                        {t.minuteDate ?? new Date(t.createdAt).toLocaleDateString('vi-VN')}
                      </td>
                      <td className="px-3.5 py-3 text-xs min-w-[150px]">
                        {t.scope === 'INTRA_UNIT' ? (
                          <span className="font-medium text-slate-800">{t.toUnitName}</span>
                        ) : (
                          <span>{t.fromUnitName} ➔ <strong>{t.toUnitName}</strong></span>
                        )}
                      </td>
                      <td className="px-3.5 py-3 text-center whitespace-nowrap">
                        <button
                          onClick={() => void openDetail(t.id)}
                          className="inline-flex items-center px-2 py-0.5 text-xs font-bold font-mono text-[#0B3D91] bg-blue-50 hover:bg-blue-100 border border-blue-200 rounded-full underline cursor-pointer tabular-nums"
                        >
                          {t.itemCount ?? 1}
                        </button>
                      </td>
                      <td className="px-3.5 py-3 text-xs whitespace-nowrap">{t.requestedByName}</td>
                      <td className="px-3.5 py-3 text-center whitespace-nowrap">
                        {t.isLocked ? (
                          <span className="inline-flex items-center gap-1 whitespace-nowrap px-2 py-0.5 text-[11px] font-semibold bg-slate-100 text-slate-700 border border-slate-300 rounded-full">
                            <Lock className="w-3 h-3 shrink-0" /> Đã khóa
                          </span>
                        ) : (
                          <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 text-[11px] text-emerald-700 bg-emerald-50 border border-emerald-200 rounded-full">
                            Mở
                          </span>
                        )}
                      </td>
                      <td className="px-3.5 py-3 min-w-[200px]">
                        <div className="flex items-center gap-1.5 flex-wrap">
                          <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 text-[10px] font-semibold rounded-full bg-blue-50 text-[#0B3D91] border border-blue-200">
                            {t.isUserAssignment ? 'Gán nhân sự SD' : viEnum(t.status, WORKFLOW_STATUS_VI)}
                          </span>
                          {t.signedMinuteFileName && (
                            <button onClick={() => void handleDownloadSignedMinute(t)} className="inline-flex items-center gap-1 whitespace-nowrap px-2 py-0.5 text-[10px] font-semibold rounded-full bg-teal-50 text-teal-700 border border-teal-200 cursor-pointer">
                              <Download className="w-3 h-3 shrink-0" /> Biên bản ký
                            </button>
                          )}
                        </div>
                        <div className="text-xs text-slate-500 mt-0.5">{t.reason}</div>
                      </td>
                      <td className="px-3.5 py-3 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1">
                          <button onClick={() => void openDetail(t.id)} title="Xem danh sách TS & biên bản ký" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                            <Eye className="w-4 h-4" />
                          </button>
                          {canLockOrInterUnit && (
                            <button onClick={() => void handleToggleLock(t)} title={t.isLocked ? 'Mở khóa cập nhật' : 'Khóa cập nhật biên bản'} className="p-1.5 text-slate-600 hover:text-slate-900 hover:bg-slate-100 rounded-lg cursor-pointer">
                              {t.isLocked ? <Unlock className="w-4 h-4" /> : <Lock className="w-4 h-4" />}
                            </button>
                          )}
                          {t.status === 'PENDING_APPROVAL' && !t.isLocked && (t.scope === 'INTRA_UNIT' ? canCreate : canLockOrInterUnit) && (
                            <>
                              <button onClick={() => openEdit(t)} title="Sửa phiếu" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer">
                                <Pencil className="w-4 h-4" />
                              </button>
                              <button onClick={() => void handleDelete(t)} title="Hủy/Xóa phiếu" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer">
                                <Trash2 className="w-4 h-4" />
                              </button>
                            </>
                          )}
                          {t.status === 'PENDING_APPROVAL' && canApproveTransfer && (
                            <button onClick={() => void handleApprove(t.id)} className="px-2.5 py-1 text-xs font-semibold bg-purple-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer whitespace-nowrap">
                              <ShieldCheck className="w-3.5 h-3.5 shrink-0" /> Duyệt
                            </button>
                          )}
                          {t.status === 'APPROVED' && isAdmin && (
                            <button onClick={() => void handleConfirm(t.id)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer whitespace-nowrap">
                              <CheckCircle2 className="w-3.5 h-3.5 shrink-0" /> Bàn giao
                            </button>
                          )}
                        </div>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      ) : (
        <form onSubmit={handleRestructure} className="bg-white rounded-xl border border-slate-200 p-6 max-w-2xl space-y-4">
          <h2 className="text-base font-bold text-slate-900">Chuyển giao hàng loạt khi Chia tách / Sáp nhập Đơn vị (Điều 34.1)</h2>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị nguồn (bàn giao đi)</label>
              <select value={srcUnitId} onChange={(e) => setSrcUnitId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị đích (tiếp nhận)</label>
              <select value={tgtUnitId} onChange={(e) => setTgtUnitId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
              </select>
            </div>
          </div>
          <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
            <input required value={restructDecision} onChange={(e) => setRestructDecision(e.target.value)} placeholder="Số Quyết định tái cơ cấu" className="px-3 py-2 text-sm border rounded-lg" />
            <input required value={restructReason} onChange={(e) => setRestructReason(e.target.value)} placeholder="Lý do tái cơ cấu" className="px-3 py-2 text-sm border rounded-lg" />
          </div>
          <button type="submit" className="px-5 py-2.5 bg-amber-600 hover:bg-amber-700 text-white text-sm font-semibold rounded-lg cursor-pointer">
            Thực hiện Bàn giao hàng loạt (Transaction)
          </button>
        </form>
      )}

      {/* Modal: Tạo biên bản điều chuyển nội bộ / Gán nhân sự (chọn nhiều tài sản) */}
      {showBulkModal && (
        <Modal
          title={bulkIsAssign ? 'Gán nhân sự sử dụng tài sản (Hàng loạt)' : 'Tạo Biên bản điều chuyển nội bộ mới (Chọn nhiều TS)'}
          subtitle="Theo HDSD mục 5 & 6 — Chọn nhiều phiên bản tài sản bằng checkbox trong 1 biên bản duy nhất."
          onClose={() => setShowBulkModal(false)}
          maxWidthClass="max-w-3xl"
        >
          <form onSubmit={handleCreateBulkMinute} className="space-y-4">
            <div className="grid grid-cols-1 sm:grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Số biên bản (tự sinh nếu trống)</label>
                <input value={bulkRequestNo} onChange={(e) => setBulkRequestNo(e.target.value)} placeholder="VD: 03/2026-CNTT" className="w-full px-3 py-2 text-sm border rounded-lg font-mono" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Ngày biên bản *</label>
                <input type="date" required value={bulkDate} onChange={(e) => setBulkDate(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Đơn vị *</label>
                <select value={bulkUnitId} onChange={(e) => { setBulkUnitId(e.target.value); setBulkSelectedIds(new Set()); }} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                  {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
                </select>
              </div>
            </div>

            <div className="grid grid-cols-1 sm:grid-cols-2 gap-3">
              {!bulkIsAssign && (
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Bộ phận SD / Phòng nhận</label>
                  <select value={bulkLocId} onChange={(e) => setBulkLocId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                    <option value="">-- Giữ nguyên vị trí --</option>
                    {locations.map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}
                  </select>
                </div>
              )}
              {canCreate && (
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Nhân sự sử dụng / tiếp nhận</label>
                  <select value={bulkUserId} onChange={(e) => setBulkUserId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                    <option value="">-- Chưa chỉ định --</option>
                    {assignableUsers
                      .filter((u) => !bulkUnitId || u.unitId === bulkUnitId || isAdmin)
                      .map((u) => (
                        <option key={u.userId} value={u.userId}>
                          {u.employeeCode} — {u.fullName} ({u.unitName})
                        </option>
                      ))}
                  </select>
                </div>
              )}
            </div>

            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Nội dung / Lý do biên bản *</label>
              <input required value={bulkReason} onChange={(e) => setBulkReason(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
            </div>

            <div className="space-y-2 border border-slate-200 rounded-xl p-3 bg-slate-50/70">
              <div className="flex flex-wrap items-center justify-between gap-2">
                <div className="relative flex-1 min-w-[200px]">
                  <Search className="w-4 h-4 text-slate-400 absolute left-2.5 top-1/2 -translate-y-1/2" />
                  <input value={bulkSearch} onChange={(e) => setBulkSearch(e.target.value)} placeholder="Tìm mã tài sản / tên để tích chọn..." className="w-full pl-8 pr-3 py-1.5 text-xs border rounded-lg bg-white" />
                </div>
                <div className="text-xs font-semibold text-[#0B3D91]">Đã chọn: {bulkSelectedIds.size} tài sản</div>
              </div>
              <div className="max-h-60 overflow-y-auto divide-y divide-slate-100 bg-white rounded-lg border border-slate-200">
                {bulkEligibleAssets.length === 0 ? (
                  <div className="p-4 text-center text-xs text-slate-400">Không có tài sản khả dụng trong đơn vị này.</div>
                ) : (
                  bulkEligibleAssets.map((a) => (
                    <label key={a.id} className="flex items-center gap-3 px-3 py-2 text-xs hover:bg-blue-50/50 cursor-pointer">
                      <input type="checkbox" checked={bulkSelectedIds.has(a.id)} onChange={() => toggleBulkAsset(a.id)} />
                      <span className="font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{a.assetCode}</span>
                      <span className="flex-1 text-slate-800">{a.name}</span>
                      <span className="text-slate-400 whitespace-nowrap">{a.currentLocationName ?? '—'}</span>
                    </label>
                  ))
                )}
              </div>
            </div>

            <div className="flex justify-end gap-2">
              <button type="button" onClick={() => setShowBulkModal(false)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">
                Lưu biên bản ({bulkSelectedIds.size} TS)
              </button>
            </div>
          </form>
        </Modal>
      )}

      {/* Modal: Chi tiết biên bản & Danh sách tài sản & Upload biên bản đã ký */}
      {detailTr && (
        <Modal
          title={`Biên bản ${detailTr.requestNo} (${detailTr.itemCount ?? 1} tài sản)`}
          subtitle={`${detailTr.isUserAssignment ? 'Gán nhân sự sử dụng' : detailTr.scope === 'INTRA_UNIT' ? 'Điều chuyển nội bộ' : 'Điều chuyển liên đơn vị'} · Ngày: ${detailTr.minuteDate ?? new Date(detailTr.createdAt).toLocaleDateString('vi-VN')}`}
          onClose={() => setDetailTr(null)}
          maxWidthClass="max-w-3xl"
        >
          <div className="space-y-4">
            <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs bg-slate-50 p-3.5 rounded-lg">
              <div><span className="text-slate-500">Từ đơn vị:</span><div className="font-semibold mt-0.5">{detailTr.fromUnitName}</div></div>
              <div><span className="text-slate-500">Đến đơn vị:</span><div className="font-semibold mt-0.5">{detailTr.toUnitName}</div></div>
              <div><span className="text-slate-500">Người lập:</span><div className="mt-0.5">{detailTr.requestedByName}</div></div>
              <div><span className="text-slate-500">Khóa cập nhật:</span><div className="font-semibold mt-0.5">{detailTr.isLocked ? 'Đã khóa' : 'Đang mở'}</div></div>
            </div>

            {/* Signed Minute Upload / Download */}
            <div className="flex flex-wrap items-center justify-between gap-2 p-3 rounded-lg bg-teal-50/60 border border-teal-200 text-xs">
              <div>
                <span className="font-semibold text-teal-900">Biên bản đã ký đính kèm:</span>{' '}
                {detailTr.signedMinuteFileName ? (
                  <button onClick={() => void handleDownloadSignedMinute(detailTr)} className="text-[#0B3D91] font-semibold underline cursor-pointer ml-1">
                    {detailTr.signedMinuteFileName}
                  </button>
                ) : (
                  <span className="text-slate-500">Chưa upload</span>
                )}
              </div>
              {canCreate && !detailTr.isLocked && (
                <div className="flex flex-wrap items-center gap-2">
                  {detailTr.signedMinuteFileName && (
                    <button
                      type="button"
                      onClick={() => void handleDeleteSignedMinute(detailTr)}
                      className="inline-flex items-center gap-1 px-2.5 py-1.5 bg-white border border-rose-300 text-rose-700 font-semibold rounded-lg cursor-pointer hover:bg-rose-50"
                    >
                      <Trash2 className="w-3.5 h-3.5" /> Xóa biên bản ký
                    </button>
                  )}
                  <label className="inline-flex items-center gap-1.5 px-3 py-1.5 bg-white border border-teal-300 text-teal-800 font-semibold rounded-lg cursor-pointer hover:bg-teal-50">
                    <Upload className="w-3.5 h-3.5" /> Tải lên biên bản ký (PDF/Ảnh)
                    <input type="file" accept=".pdf,.png,.jpg,.jpeg" className="hidden" onChange={(e) => { const f = e.target.files?.[0]; if (f) void handleUploadSignedMinute(detailTr, f); }} />
                  </label>
                </div>
              )}
            </div>

            {/* Items inside minute */}
            <div className="border border-slate-200 rounded-xl overflow-x-auto">
              <table className="w-full text-xs text-left">
                <thead className="bg-slate-50 border-b text-slate-500 uppercase">
                  <tr>
                    <th className="px-3 py-2.5">Mã TS</th>
                    <th className="px-3 py-2.5">Tên tài sản</th>
                    <th className="px-3 py-2.5">Phòng cũ ➔ mới</th>
                    <th className="px-3 py-2.5">Nhân sự SD</th>
                    {!detailTr.isLocked && canCreate && <th className="px-3 py-2.5 text-right">Xóa</th>}
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {(detailTr.items && detailTr.items.length > 0) ? (
                    detailTr.items.map((it) => (
                      <tr key={it.id}>
                        <td className="px-3 py-2 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{it.assetCode}</td>
                        <td className="px-3 py-2">{it.assetName}</td>
                        <td className="px-3 py-2 whitespace-nowrap">{it.fromLocationName ?? '—'} ➔ <strong>{it.toLocationName ?? '—'}</strong></td>
                        <td className="px-3 py-2 whitespace-nowrap">{it.toAssignedUserName ?? '—'}</td>
                        {!detailTr.isLocked && canCreate && (
                          <td className="px-3 py-2 text-right">
                            <button onClick={() => void handleRemoveMinuteItem(it.id)} className="p-1 text-rose-600 hover:bg-rose-50 rounded cursor-pointer"><Trash2 className="w-3.5 h-3.5" /></button>
                          </td>
                        )}
                      </tr>
                    ))
                  ) : (
                    <tr>
                      <td className="px-3 py-2 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{detailTr.assetCode}</td>
                      <td className="px-3 py-2">{detailTr.assetName}</td>
                      <td className="px-3 py-2 whitespace-nowrap">{detailTr.fromLocationName ?? '—'} ➔ <strong>{detailTr.toLocationName ?? '—'}</strong></td>
                      <td className="px-3 py-2">—</td>
                      {!detailTr.isLocked && canCreate && <td />}
                    </tr>
                  )}
                </tbody>
              </table>
            </div>

            {!detailTr.isLocked && canCreate && (
              <div className="flex gap-2">
                <select value={addItemAssetId} onChange={(e) => setAddItemAssetId(e.target.value)} className="flex-1 px-3 py-2 text-xs border rounded-lg bg-white">
                  <option value="">-- Thêm tài sản cùng đơn vị vào biên bản --</option>
                  {assets
                    .filter((a) => {
                      if (a.isUnderLeaseOrJv || a.status === 'LEASED_OR_JV') return false;
                      if (detailTr.scope === 'INTRA_UNIT' && a.managingUnitId !== detailTr.toUnitId) return false;
                      const existingIds = new Set((detailTr.items ?? []).map((x) => x.assetId));
                      if (existingIds.size === 0) existingIds.add(detailTr.assetId);
                      return !existingIds.has(a.id);
                    })
                    .map((a) => (
                      <option key={a.id} value={a.id}>{a.assetCode} — {a.name}</option>
                    ))}
                </select>
                <button type="button" onClick={() => void handleAddMinuteItem()} className="px-3.5 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer whitespace-nowrap">
                  + Thêm vào biên bản
                </button>
              </div>
            )}
          </div>
        </Modal>
      )}

      {/* Modal: (i) Nhân sự được cấp quyền quản lý tài sản của đơn vị */}
      {showManagers && (
        <Modal
          title="Nhân sự được cấp quyền quản lý tài sản các đơn vị"
          subtitle="Nếu cần bổ sung nhân sự quản lý, đơn vị gửi thông tin về Phòng HT&CNTT để cấp quyền tại /admin/users."
          onClose={() => setShowManagers(false)}
          maxWidthClass="max-w-2xl"
        >
          <div className="border border-slate-200 rounded-xl overflow-x-auto">
            <table className="w-full text-xs text-left">
              <thead className="bg-slate-50 border-b text-slate-500 uppercase">
                <tr>
                  <th className="px-3 py-2.5">Mã CB</th>
                  <th className="px-3 py-2.5">Họ và tên</th>
                  <th className="px-3 py-2.5">Đơn vị</th>
                  <th className="px-3 py-2.5">Quyền</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {managers.map((m) => (
                  <tr key={m.userId}>
                    <td className="px-3 py-2 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{m.employeeCode}</td>
                    <td className="px-3 py-2">
                      <div className="font-medium text-slate-900">{m.fullName}</div>
                      <div className="text-slate-400">{m.email}</div>
                    </td>
                    <td className="px-3 py-2">{m.unitName}</td>
                    <td className="px-3 py-2 whitespace-nowrap">
                      <span className={`inline-flex items-center whitespace-nowrap px-2 py-0.5 text-[10px] font-semibold rounded-full border ${ROLE_LABELS[m.roleCode as SystemRole]?.color ?? 'bg-slate-100 text-slate-700'}`}>
                        {ROLE_LABELS[m.roleCode as SystemRole]?.short ?? m.roleCode}
                      </span>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </Modal>
      )}

      {/* Modal: Sửa phiếu đơn lẻ */}
      {editTr && (
        <Modal title={`Chỉnh sửa phiếu ${editTr.requestNo}`} onClose={() => setEditTr(null)}>
          <form onSubmit={handleUpdate} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Đơn vị tiếp nhận</label>
              <select value={editToUnitId} onChange={(e) => setEditToUnitId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Phòng nhận (tùy chọn)</label>
              <select value={editToLocId} onChange={(e) => setEditToLocId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                <option value="">-- Giữ nguyên --</option>
                {locations.map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Nhân sự tiếp nhận (tùy chọn)</label>
              <select value={editToAssignedUserId} onChange={(e) => setEditToAssignedUserId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                <option value="">-- Không chỉ định --</option>
                {assignableUsers
                  .filter((u) => !editToUnitId || u.unitId === editToUnitId || isAdmin)
                  .map((u) => (
                    <option key={u.userId} value={u.userId}>
                      {u.employeeCode} — {u.fullName} ({u.unitName})
                    </option>
                  ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Lý do điều chuyển *</label>
              <input required value={editReason} onChange={(e) => setEditReason(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="flex justify-end gap-2 pt-2">
              <button type="button" onClick={() => setEditTr(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
