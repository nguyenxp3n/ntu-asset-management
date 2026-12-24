import React, { useEffect, useState } from 'react';
import { Activity, CalendarPlus, CheckCircle2, DoorOpen, Eye, FileCheck2, LogIn, Pencil, Plus, Trash2 } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { LEASE_METHOD_VI, WORKFLOW_STATUS_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { QrScannerBox } from '../components/QrScannerBox';
import { Modal } from '../components/DetailModal';
import type { AssetItem, ExploitationContract } from '../types/api';

interface UsageLog {
  id: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  loggedByName: string;
  usageDate: string;
  hoursUsed: number;
  sessionCount: number;
  note?: string;
}

interface GatePass {
  id: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  carrierName: string;
  securityName: string;
  purpose: string;
  checkedOutAt: string;
  returnedAt?: string | null;
}

interface CarrierUserOption {
  id?: string;
  userId?: string;
  employeeCode: string;
  fullName: string;
  unitName: string;
}

const fmtVnd = (n: number) => `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;
const INELIGIBLE_CONTRACT_STATUSES = new Set([
  'LIQUIDATED',
  'DESTROYED',
  'WRITTEN_OFF',
  'PENDING_DISPOSAL',
  'LEASED_OR_JV',
]);

export function OperationsUsagePage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const canMutateUsage = hasRole(
    'INFRA_IT_ADMIN',
    'RECTOR',
    'FINANCE_STAFF',
    'LAB_COORD',
    'UNIT_MANAGER',
    'ASSET_TECHNICIAN',
    'STAFF',
    'GATE_SECURITY'
  );
  const canManageGate = hasRole('GATE_SECURITY', 'INFRA_IT_ADMIN');
  const canManageContracts = hasRole('INFRA_IT_ADMIN', 'RECTOR');
  const canCloseContracts = hasRole('FINANCE_STAFF', 'INFRA_IT_ADMIN', 'RECTOR');
  const [tab, setTab] = useState<'usage' | 'gate' | 'contracts'>('usage');

  const [usageLogs, setUsageLogs] = useState<UsageLog[]>([]);
  const [gatePasses, setGatePasses] = useState<GatePass[]>([]);
  const [contracts, setContracts] = useState<ExploitationContract[]>([]);
  const [assets, setAssets] = useState<AssetItem[]>([]);
  const [carrierUsers, setCarrierUsers] = useState<CarrierUserOption[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Usage form
  const [uAssetId, setUAssetId] = useState('');
  const [uDate, setUDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [uHours, setUHours] = useState('4');
  const [uNote, setUNote] = useState('');

  // Usage detail/edit
  const [detailUsage, setDetailUsage] = useState<UsageLog | null>(null);
  const [editUsage, setEditUsage] = useState<UsageLog | null>(null);
  const [editUDate, setEditUDate] = useState('');
  const [editUHours, setEditUHours] = useState('1');
  const [editUSessions, setEditUSessions] = useState('1');
  const [editUNote, setEditUNote] = useState('');

  // Gate pass form + detail/edit
  const [gateCarrierId, setGateCarrierId] = useState('');
  const [gatePurpose, setGatePurpose] = useState('Mang thiết bị đi bảo dưỡng / công tác ngoài Trường');
  const [detailGate, setDetailGate] = useState<GatePass | null>(null);
  const [editGate, setEditGate] = useState<GatePass | null>(null);
  const [editGateCarrierId, setEditGateCarrierId] = useState('');
  const [editGatePurpose, setEditGatePurpose] = useState('');

  // Contract form + detail/edit/extend/close
  const [cProposal, setCProposal] = useState('DA-KT-2026-02');
  const [cContractNo, setCContractNo] = useState('');
  const [cAssetId, setCAssetId] = useState('');
  const [cPartner, setCPartner] = useState('');
  const [cMethod, setCMethod] = useState<'DIRECT_LEASE' | 'AUCTION'>('DIRECT_LEASE');
  const [cStart, setCStart] = useState(() => new Date().toISOString().slice(0, 10));
  const [cEnd, setCEnd] = useState(() => new Date(Date.now() + 20 * 86400000).toISOString().slice(0, 10));
  const [cValue, setCValue] = useState('35000000');
  const [cCostDep, setCCostDep] = useState('0');
  const [cCostVal, setCCostVal] = useState('0');
  const [cCostMgmt, setCCostMgmt] = useState('0');
  const [cCostOther, setCCostOther] = useState('0');
  const [cHasDocs, setCHasDocs] = useState(true);

  const [detailContract, setDetailContract] = useState<ExploitationContract | null>(null);
  const [editContract, setEditContract] = useState<ExploitationContract | null>(null);
  const [editCPartner, setEditCPartner] = useState('');
  const [editCMethod, setEditCMethod] = useState<'DIRECT_LEASE' | 'AUCTION'>('DIRECT_LEASE');
  const [editCStart, setEditCStart] = useState('');
  const [editCEnd, setEditCEnd] = useState('');
  const [editCValue, setEditCValue] = useState('0');
  const [editCCostDep, setEditCCostDep] = useState('0');
  const [editCCostVal, setEditCCostVal] = useState('0');
  const [editCCostMgmt, setEditCCostMgmt] = useState('0');
  const [editCCostOther, setEditCCostOther] = useState('0');

  const [extendContract, setExtendContract] = useState<ExploitationContract | null>(null);
  const [extendEndDate, setExtendEndDate] = useState('');
  const [extendValue, setExtendValue] = useState('0');

  const [closeContract, setCloseContract] = useState<ExploitationContract | null>(null);
  const [closeAddedInvestment, setCloseAddedInvestment] = useState('0');

  const eligibleContractAssets = assets.filter(
    (a) => !a.isUnderLeaseOrJv && !INELIGIBLE_CONTRACT_STATUSES.has(a.status)
  );

  const loadData = async () => {
    try {
      const [uRes, gRes, cRes, aRes, cuRes] = await Promise.all([
        api.get<UsageLog[]>('/usage-logs'),
        api.get<GatePass[]>('/gate-passes'),
        api.get<ExploitationContract[]>('/exploitation-contracts'),
        api.get<AssetItem[]>('/assets'),
        canManageGate
          ? api.get<CarrierUserOption[]>('/gate-passes/carrier-users')
          : Promise.resolve({ data: [] as CarrierUserOption[] }),
      ]);
      setUsageLogs(uRes.data);
      setGatePasses(gRes.data);
      setContracts(cRes.data);
      setAssets(aRes.data);
      if (canManageGate) {
        setCarrierUsers(cuRes.data);
        if (!gateCarrierId && cuRes.data.length > 0) {
          setGateCarrierId(cuRes.data[0].userId ?? cuRes.data[0].id ?? '');
        }
      }
      if (!uAssetId && aRes.data.length > 0) {
        setUAssetId(aRes.data[0].id);
      }
      const nextEligible = aRes.data.filter(
        (a) => !a.isUnderLeaseOrJv && !INELIGIBLE_CONTRACT_STATUSES.has(a.status)
      );
      if ((!cAssetId || !nextEligible.some((a) => a.id === cAssetId)) && nextEligible.length > 0) {
        setCAssetId(nextEligible[0].id);
      }
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<UsageLog[]>('/usage-logs'),
      api.get<GatePass[]>('/gate-passes'),
      api.get<ExploitationContract[]>('/exploitation-contracts'),
      api.get<AssetItem[]>('/assets'),
      canManageGate
        ? api.get<CarrierUserOption[]>('/gate-passes/carrier-users')
        : Promise.resolve({ data: [] as CarrierUserOption[] }),
    ])
      .then(([uRes, gRes, cRes, aRes, cuRes]) => {
        if (!active) return;
        setUsageLogs(uRes.data);
        setGatePasses(gRes.data);
        setContracts(cRes.data);
        setAssets(aRes.data);
        if (canManageGate) {
          setCarrierUsers(cuRes.data);
          if (cuRes.data.length > 0) {
            setGateCarrierId(cuRes.data[0].userId ?? cuRes.data[0].id ?? '');
          }
        }
        if (aRes.data.length > 0) setUAssetId(aRes.data[0].id);
        const nextEligible = aRes.data.filter(
          (a) => !a.isUnderLeaseOrJv && !INELIGIBLE_CONTRACT_STATUSES.has(a.status)
        );
        if (nextEligible.length > 0) setCAssetId(nextEligible[0].id);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, [canManageGate]);

  const handleAddUsage = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.post('/usage-logs', {
        assetId: uAssetId,
        usageDate: uDate,
        hoursUsed: Number(uHours),
        sessionCount: 1,
        note: uNote,
      });
      setUNote('');
      setNotice('Đã ghi Nhật ký sử dụng thiết bị (Điều 15.1.b QĐ 686).');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditUsage = (u: UsageLog) => {
    setEditUsage(u);
    setEditUDate(u.usageDate);
    setEditUHours(String(u.hoursUsed));
    setEditUSessions(String(u.sessionCount));
    setEditUNote(u.note ?? '');
  };

  const handleUpdateUsage = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editUsage) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/usage-logs/${editUsage.id}`, {
        usageDate: editUDate,
        hoursUsed: Number(editUHours),
        sessionCount: Number(editUSessions),
        note: editUNote,
      });
      setEditUsage(null);
      setNotice('Đã cập nhật nhật ký sử dụng.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteUsage = async (u: UsageLog) => {
    if (!window.confirm(`Xác nhận xóa dòng nhật ký sử dụng thiết bị ${u.assetCode} ngày ${u.usageDate}?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/usage-logs/${u.id}`);
      setNotice('Đã xóa nhật ký sử dụng.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleGateCheckOut = async (qrCode: string) => {
    if (!gateCarrierId) {
      setError('Vui lòng chọn cán bộ / người mang tài sản ra cổng.');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.post('/gate-passes/check-out', { qrCode, carrierUserId: gateCarrierId, purpose: gatePurpose });
      setNotice(`Đã ghi nhận sổ ra cổng cho mã ${qrCode} (Điều 14.2).`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleGateCheckIn = async (id: string) => {
    setError(null);
    setNotice(null);
    try {
      await api.post(`/gate-passes/${id}/check-in`);
      setNotice('Đã xác nhận mang tài sản trả lại vào cổng Trường.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditGate = (g: GatePass) => {
    setEditGate(g);
    setEditGatePurpose(g.purpose);
    const matched = carrierUsers.find((cu) => cu.fullName === g.carrierName);
    setEditGateCarrierId(matched ? (matched.userId ?? matched.id ?? '') : (gateCarrierId || ''));
  };

  const handleUpdateGate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editGate) return;
    if (!editGateCarrierId) {
      setError('Vui lòng chọn người mang tài sản ra cổng.');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.put(`/gate-passes/${editGate.id}`, { carrierUserId: editGateCarrierId, purpose: editGatePurpose });
      setEditGate(null);
      setNotice('Đã cập nhật thông tin phiếu ra cổng.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteGate = async (g: GatePass) => {
    if (!window.confirm(`Xác nhận xóa phiếu ra cổng của thiết bị ${g.assetCode}?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/gate-passes/${g.id}`);
      setNotice('Đã xóa phiếu ra cổng.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCreateContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!cAssetId) {
      setError('Không có tài sản khả dụng để lập hợp đồng cho thuê / liên kết.');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.post('/exploitation-contracts', {
        proposalNo: cProposal,
        contractNo: cContractNo,
        assetId: cAssetId,
        partnerName: cPartner,
        leaseMethod: cMethod,
        startDate: cStart,
        endDate: cEnd,
        contractValue: Math.max(0, Number(cValue) || 0),
        costDepreciation: Math.max(0, Number(cCostDep) || 0),
        costValuationAuction: Math.max(0, Number(cCostVal) || 0),
        costManagement: Math.max(0, Number(cCostMgmt) || 0),
        costOther: Math.max(0, Number(cCostOther) || 0),
        hasThreeRequiredDocs: cHasDocs,
      });
      setCContractNo('');
      setCPartner('');
      setCCostDep('0');
      setCCostVal('0');
      setCCostMgmt('0');
      setCCostOther('0');
      setNotice('Đã lưu Hợp đồng khai thác/cho thuê (tự động kích hoạt khóa điều chuyển BR-05 và đồng bộ mẫu 04/CKTS).');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditContract = (c: ExploitationContract) => {
    setEditContract(c);
    setEditCPartner(c.partnerName);
    setEditCMethod(c.leaseMethod as 'DIRECT_LEASE' | 'AUCTION');
    setEditCStart(c.startDate);
    setEditCEnd(c.endDate);
    setEditCValue(String(c.contractValue));
    setEditCCostDep(String(c.costDepreciation ?? 0));
    setEditCCostVal(String(c.costValuationAuction ?? 0));
    setEditCCostMgmt(String(c.costManagement ?? 0));
    setEditCCostOther(String(c.costOther ?? 0));
  };

  const handleUpdateContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editContract) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/exploitation-contracts/${editContract.id}`, {
        partnerName: editCPartner,
        leaseMethod: editCMethod,
        startDate: editCStart,
        endDate: editCEnd,
        contractValue: Math.max(0, Number(editCValue) || 0),
        costDepreciation: Math.max(0, Number(editCCostDep) || 0),
        costValuationAuction: Math.max(0, Number(editCCostVal) || 0),
        costManagement: Math.max(0, Number(editCCostMgmt) || 0),
        costOther: Math.max(0, Number(editCCostOther) || 0),
      });
      setEditContract(null);
      setNotice(`Đã cập nhật hợp đồng ${editContract.contractNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openExtendContract = (c: ExploitationContract) => {
    setExtendContract(c);
    setExtendEndDate(c.endDate);
    setExtendValue(String(c.contractValue));
  };

  const handleExtendContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!extendContract) return;
    setError(null);
    setNotice(null);
    try {
      await api.post(`/exploitation-contracts/${extendContract.id}/extend`, {
        newEndDate: extendEndDate,
        newContractValue: Math.max(0, Number(extendValue) || 0),
      });
      setNotice(`Đã gia hạn hợp đồng ${extendContract.contractNo}.`);
      setExtendContract(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openCloseContract = (c: ExploitationContract) => {
    setCloseContract(c);
    setCloseAddedInvestment(String(c.lesseeAddedInvestmentValue ?? 0));
  };

  const handleCloseContract = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!closeContract) return;
    setError(null);
    setNotice(null);
    try {
      await api.post(`/exploitation-contracts/${closeContract.id}/close`, {
        lesseeAddedInvestmentValue: Math.max(0, Number(closeAddedInvestment) || 0),
      });
      setNotice(`Đã thanh lý/đóng hợp đồng ${closeContract.contractNo} và mở khóa tài sản.`);
      setCloseContract(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteContract = async (c: ExploitationContract) => {
    if (!window.confirm(`Xác nhận xóa hợp đồng ${c.contractNo}? Tài sản sẽ được mở khóa trạng thái cho thuê (BR-05).`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/exploitation-contracts/${c.id}`);
      setNotice(`Đã xóa hợp đồng ${c.contractNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col xl:flex-row xl:items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-xl font-bold text-slate-900">Nhật ký Sử dụng, Ra/Vào cổng & Khai thác Cho thuê</h1>
          <p className="text-sm text-slate-500 mt-0.5">Điều 15.1.b (Tần suất sử dụng) · Điều 14.2 (Sổ cổng Văn phòng Trường) · Điều 20–24 (Cho thuê/Liên kết).</p>
        </div>
        <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
          <button onClick={() => setTab('usage')} className={`px-3 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'usage' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Activity className="w-4 h-4 shrink-0" /> Nhật ký SD ({usageLogs.length})
          </button>
          <button onClick={() => setTab('gate')} className={`px-3 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'gate' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <DoorOpen className="w-4 h-4 shrink-0" /> Sổ Ra/Vào cổng ({gatePasses.length})
          </button>
          <button onClick={() => setTab('contracts')} className={`px-3 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'contracts' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <FileCheck2 className="w-4 h-4 shrink-0" /> Khai thác/Cho thuê ({contracts.length})
          </button>
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {tab === 'usage' && (
        <div className="space-y-4">
          {canMutateUsage && (
            <form onSubmit={handleAddUsage} className="bg-white rounded-xl border border-slate-200 p-4 grid grid-cols-1 md:grid-cols-6 gap-3 items-end">
              <select value={uAssetId} onChange={(e) => setUAssetId(e.target.value)} className="px-3 py-2 text-sm border rounded-lg bg-white md:col-span-2">
                {assets.map((a) => <option key={a.id} value={a.id}>{a.assetCode} — {a.name}</option>)}
              </select>
              <input type="date" value={uDate} onChange={(e) => setUDate(e.target.value)} className="px-3 py-2 text-sm border rounded-lg" />
              <input type="number" step="0.5" min={0} value={uHours} onChange={(e) => setUHours(e.target.value)} placeholder="Số giờ" className="px-3 py-2 text-sm border rounded-lg" />
              <input value={uNote} onChange={(e) => setUNote(e.target.value)} placeholder="Mục đích / Lớp thực hành..." className="px-3 py-2 text-sm border rounded-lg" />
              <button type="submit" className="px-3 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-1 cursor-pointer">
                <Plus className="w-4 h-4" /> Ghi nhật ký
              </button>
            </form>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Ngày</th>
                  <th className="px-4 py-3">Thiết bị</th>
                  <th className="px-4 py-3 text-right">Giờ / Lượt</th>
                  <th className="px-4 py-3">Người ghi</th>
                  <th className="px-4 py-3">Ghi chú</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {usageLogs.map((u) => (
                  <tr key={u.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 text-xs font-mono whitespace-nowrap tabular-nums text-slate-600">{u.usageDate}</td>
                    <td className="px-4 py-3 font-medium text-slate-900 min-w-[220px]">{u.assetCode} — {u.assetName}</td>
                    <td className="px-4 py-3 text-right font-mono text-xs font-semibold whitespace-nowrap tabular-nums">{u.hoursUsed}h ({u.sessionCount} lượt)</td>
                    <td className="px-4 py-3 text-xs text-slate-600 whitespace-nowrap">{u.loggedByName}</td>
                    <td className="px-4 py-3 text-xs text-slate-500 min-w-[180px]">{u.note ?? '—'}</td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setDetailUsage(u)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {canMutateUsage && (
                          <>
                            <button onClick={() => openEditUsage(u)} title="Sửa nhật ký" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void handleDeleteUsage(u)} title="Xóa nhật ký" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
                          </>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {tab === 'gate' && (
        <div className="space-y-4">
          {canManageGate && (
            <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
              <div className="text-sm font-bold text-slate-900">Quét QR Ghi nhận tài sản công mang ra khỏi Trường (Văn phòng Trường — Điều 14.2)</div>
              <div className="grid grid-cols-1 md:grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Cán bộ / Người mang tài sản ra cổng *</label>
                  <select value={gateCarrierId} onChange={(e) => setGateCarrierId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                    <option value="">-- Chọn cán bộ mang tài sản --</option>
                    {carrierUsers.map((cu) => {
                      const cid = cu.userId ?? cu.id ?? '';
                      return (
                        <option key={cid} value={cid}>
                          {cu.employeeCode} — {cu.fullName} ({cu.unitName})
                        </option>
                      );
                    })}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-600 mb-1">Lý do mang tài sản ra cổng</label>
                  <input value={gatePurpose} onChange={(e) => setGatePurpose(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" placeholder="Lý do mang thiết bị ra cổng..." />
                </div>
              </div>
              <QrScannerBox onScan={(qr) => void handleGateCheckOut(qr)} placeholder="Quét hoặc nhập mã QR để ghi nhận RA CỔNG..." />
            </div>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Thiết bị</th>
                  <th className="px-4 py-3">Người mang / Lý do</th>
                  <th className="px-4 py-3">Giờ ra cổng</th>
                  <th className="px-4 py-3">Giờ trả lại</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {gatePasses.length === 0 ? (
                  <tr><td colSpan={5} className="px-4 py-8 text-center text-slate-400">Chưa có lượt mang tài sản ra/vào cổng nào.</td></tr>
                ) : (
                  gatePasses.map((g) => (
                    <tr key={g.id} className="hover:bg-slate-50/70 transition-colors">
                      <td className="px-4 py-3 font-medium min-w-[200px]">{g.assetCode} — {g.assetName}</td>
                      <td className="px-4 py-3 text-xs min-w-[200px]"><strong>{g.carrierName}</strong> · {g.purpose}</td>
                      <td className="px-4 py-3 text-xs text-slate-600 whitespace-nowrap tabular-nums">{new Date(g.checkedOutAt).toLocaleString('vi-VN')}</td>
                      <td className="px-4 py-3 text-xs whitespace-nowrap tabular-nums">{g.returnedAt ? new Date(g.returnedAt).toLocaleString('vi-VN') : <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-amber-50 text-amber-800 border border-amber-200 rounded-full">Đang ở ngoài Trường</span>}</td>
                      <td className="px-4 py-3 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1">
                          <button onClick={() => setDetailGate(g)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                          {canManageGate && (
                            <button onClick={() => openEditGate(g)} title="Sửa phiếu cổng" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                          )}
                          {isAdmin && (
                            <button onClick={() => void handleDeleteGate(g)} title="Xóa phiếu cổng" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
                          )}
                          {canManageGate && !g.returnedAt && (
                            <button onClick={() => void handleGateCheckIn(g.id)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer">
                              <LogIn className="w-3.5 h-3.5" /> Đã trả lại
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
      )}

      {tab === 'contracts' && (
        <div className="space-y-4">
          {canManageContracts && (
            <form onSubmit={handleCreateContract} className="bg-white rounded-xl border border-slate-200 p-5 space-y-3">
              <div className="text-sm font-bold text-slate-900">Lưu Hồ sơ Đề án & Hợp đồng Cho thuê/Liên kết (BR-10, BR-12, BR-18)</div>
              <div className="grid grid-cols-1 md:grid-cols-4 gap-3">
                <input required value={cProposal} onChange={(e) => setCProposal(e.target.value)} placeholder="Số Đề án" className="px-3 py-2 text-sm border rounded-lg" />
                <input required value={cContractNo} onChange={(e) => setCContractNo(e.target.value)} placeholder="Số Hợp đồng (VD: HD-2026-02)" className="px-3 py-2 text-sm border rounded-lg" />
                <select required value={cAssetId} onChange={(e) => setCAssetId(e.target.value)} className="px-3 py-2 text-sm border rounded-lg bg-white md:col-span-2">
                  {eligibleContractAssets.length === 0 ? (
                    <option value="">-- Không có tài sản khả dụng --</option>
                  ) : (
                    eligibleContractAssets.map((a) => <option key={a.id} value={a.id}>{a.assetCode} — {a.name}</option>)
                  )}
                </select>
              </div>
              <div className="grid grid-cols-1 md:grid-cols-5 gap-3">
                <input required value={cPartner} onChange={(e) => setCPartner(e.target.value)} placeholder="Tên đối tác thuê..." className="px-3 py-2 text-sm border rounded-lg md:col-span-2" />
                <select value={cMethod} onChange={(e) => setCMethod(e.target.value as 'DIRECT_LEASE' | 'AUCTION')} className="px-3 py-2 text-sm border rounded-lg bg-white">
                  <option value="DIRECT_LEASE">Trực tiếp (&lt;30 ngày / &lt;50tr)</option>
                  <option value="AUCTION">Đấu giá cho thuê</option>
                </select>
                <input type="date" required value={cStart} onChange={(e) => setCStart(e.target.value)} className="px-3 py-2 text-sm border rounded-lg" />
                <input type="date" required value={cEnd} onChange={(e) => setCEnd(e.target.value)} className="px-3 py-2 text-sm border rounded-lg" />
              </div>
              <div className="grid grid-cols-1 sm:grid-cols-5 gap-3">
                <div>
                  <label className="block text-[11px] font-semibold text-slate-600 mb-1">Giá trị HĐ (VNĐ) *</label>
                  <input type="number" min={0} required value={cValue} onChange={(e) => setCValue(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
                </div>
                <div>
                  <label className="block text-[11px] font-semibold text-slate-600 mb-1">CP Khấu hao (VNĐ)</label>
                  <input type="number" min={0} value={cCostDep} onChange={(e) => setCCostDep(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
                </div>
                <div>
                  <label className="block text-[11px] font-semibold text-slate-600 mb-1">CP Thẩm định/Đấu giá</label>
                  <input type="number" min={0} value={cCostVal} onChange={(e) => setCCostVal(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
                </div>
                <div>
                  <label className="block text-[11px] font-semibold text-slate-600 mb-1">CP Quản lý (VNĐ)</label>
                  <input type="number" min={0} value={cCostMgmt} onChange={(e) => setCCostMgmt(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
                </div>
                <div>
                  <label className="block text-[11px] font-semibold text-slate-600 mb-1">CP Hợp lý khác (VNĐ)</label>
                  <input type="number" min={0} value={cCostOther} onChange={(e) => setCCostOther(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
                </div>
              </div>
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-3">
                <label className="flex items-center gap-2 text-xs text-slate-700 cursor-pointer">
                  <input type="checkbox" checked={cHasDocs} onChange={(e) => setCHasDocs(e.target.checked)} />
                  <span>Đã đính kèm đủ 03 hồ sơ Đề án (Điều 22.1 — BR-18)</span>
                </label>
                <button type="submit" className="px-4 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg cursor-pointer">Lưu hợp đồng</button>
              </div>
            </form>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Số HĐ / Đề án</th>
                  <th className="px-4 py-3">Tài sản & Đối tác</th>
                  <th className="px-4 py-3">Thời hạn</th>
                  <th className="px-4 py-3 text-right">Doanh thu / Thuần (04/CKTS)</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {contracts.map((c) => (
                  <tr key={c.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 whitespace-nowrap">
                      <div className="font-mono font-semibold text-[#0B3D91]">{c.contractNo}</div>
                      <div className="text-xs text-slate-400">Đề án: {c.proposalNo} ({viEnum(c.leaseMethod, LEASE_METHOD_VI)})</div>
                    </td>
                    <td className="px-4 py-3 min-w-[220px]">
                      <div className="font-medium text-slate-900">{c.assetCode} — {c.assetName}</div>
                      <div className="text-xs text-slate-500">Đối tác: {c.partnerName}</div>
                    </td>
                    <td className="px-4 py-3 text-xs font-mono whitespace-nowrap tabular-nums text-slate-600">{c.startDate} → {c.endDate}</td>
                    <td className="px-4 py-3 text-right font-mono text-xs whitespace-nowrap tabular-nums">
                      <div className="font-semibold text-slate-900">{fmtVnd(c.contractValue)}</div>
                      <div className="text-emerald-700">Thuần: {fmtVnd(c.netRevenue)}</div>
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setDetailContract(c)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {canManageContracts && c.status !== 'COMPLETED' && c.status !== 'CANCELLED' && (
                          <>
                            <button onClick={() => openEditContract(c)} title="Sửa hợp đồng" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => openExtendContract(c)} title="Gia hạn hợp đồng" className="px-2 py-1 text-xs font-semibold bg-blue-50 text-[#0B3D91] hover:bg-blue-100 rounded-lg inline-flex items-center gap-1 cursor-pointer">
                              <CalendarPlus className="w-3.5 h-3.5" /> Gia hạn
                            </button>
                          </>
                        )}
                        {canCloseContracts && c.status !== 'COMPLETED' && c.status !== 'CANCELLED' && (
                          <button onClick={() => openCloseContract(c)} title="Thanh lý / Đóng hợp đồng" className="px-2 py-1 text-xs font-semibold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer">
                            <CheckCircle2 className="w-3.5 h-3.5" /> Đóng HĐ
                          </button>
                        )}
                        {canManageContracts && (
                          <button onClick={() => void handleDeleteContract(c)} title="Xóa hợp đồng" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
                        )}
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      )}

      {/* MODALS */}
      {detailUsage && (
        <Modal title="Chi tiết nhật ký sử dụng" subtitle={`${detailUsage.assetCode} — ${detailUsage.assetName}`} onClose={() => setDetailUsage(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Ngày sử dụng:</span><div className="font-bold mt-0.5">{detailUsage.usageDate}</div></div>
            <div><span className="text-slate-500">Thời lượng:</span><div className="font-mono font-bold mt-0.5">{detailUsage.hoursUsed} giờ ({detailUsage.sessionCount} lượt)</div></div>
            <div><span className="text-slate-500">Người ghi nhật ký:</span><div className="mt-0.5">{detailUsage.loggedByName}</div></div>
            <div><span className="text-slate-500">Ghi chú:</span><div className="mt-0.5">{detailUsage.note ?? '—'}</div></div>
          </div>
        </Modal>
      )}

      {editUsage && (
        <Modal title={`Sửa nhật ký sử dụng: ${editUsage.assetCode}`} onClose={() => setEditUsage(null)}>
          <form onSubmit={handleUpdateUsage} className="space-y-3 text-sm">
            <div className="grid grid-cols-3 gap-3">
              <div><label className="block text-xs font-semibold mb-1">Ngày sử dụng</label><input type="date" required value={editUDate} onChange={(e) => setEditUDate(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">Số giờ</label><input type="number" step="0.5" min={0} required value={editUHours} onChange={(e) => setEditUHours(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">Số lượt</label><input type="number" min={1} required value={editUSessions} onChange={(e) => setEditUSessions(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            </div>
            <div><label className="block text-xs font-semibold mb-1">Ghi chú / Mục đích</label><input value={editUNote} onChange={(e) => setEditUNote(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditUsage(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {detailGate && (
        <Modal title="Chi tiết phiếu ra/vào cổng" subtitle={`${detailGate.assetCode} — ${detailGate.assetName}`} onClose={() => setDetailGate(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Người mang thiết bị:</span><div className="font-bold mt-0.5">{detailGate.carrierName}</div></div>
            <div><span className="text-slate-500">Bảo vệ / VP ghi nhận:</span><div className="font-semibold mt-0.5">{detailGate.securityName}</div></div>
            <div><span className="text-slate-500">Giờ ra cổng:</span><div className="mt-0.5">{new Date(detailGate.checkedOutAt).toLocaleString('vi-VN')}</div></div>
            <div><span className="text-slate-500">Giờ trả lại:</span><div className="mt-0.5">{detailGate.returnedAt ? new Date(detailGate.returnedAt).toLocaleString('vi-VN') : 'Đang ở ngoài Trường'}</div></div>
          </div>
          <div className="text-xs"><strong>Mục đích / Lý do:</strong> {detailGate.purpose}</div>
        </Modal>
      )}

      {editGate && (
        <Modal title={`Sửa phiếu ra cổng: ${editGate.assetCode}`} onClose={() => setEditGate(null)}>
          <form onSubmit={handleUpdateGate} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold mb-1">Cán bộ / Người mang tài sản *</label>
              <select required value={editGateCarrierId} onChange={(e) => setEditGateCarrierId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                <option value="">-- Chọn cán bộ mang tài sản --</option>
                {carrierUsers.map((cu) => {
                  const cid = cu.userId ?? cu.id ?? '';
                  return (
                    <option key={cid} value={cid}>
                      {cu.employeeCode} — {cu.fullName} ({cu.unitName})
                    </option>
                  );
                })}
              </select>
            </div>
            <div><label className="block text-xs font-semibold mb-1">Lý do mang tài sản ra cổng *</label><textarea required rows={2} value={editGatePurpose} onChange={(e) => setEditGatePurpose(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditGate(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {detailContract && (
        <Modal title={`Chi tiết hợp đồng khai thác: ${detailContract.contractNo}`} subtitle={`Đề án: ${detailContract.proposalNo}`} onClose={() => setDetailContract(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Tài sản cho thuê:</span><div className="font-bold mt-0.5">{detailContract.assetCode} — {detailContract.assetName}</div></div>
            <div><span className="text-slate-500">Đối tác thuê:</span><div className="font-bold text-[#0B3D91] mt-0.5">{detailContract.partnerName}</div></div>
            <div><span className="text-slate-500">Hình thức (BR-10):</span><div className="mt-0.5">{viEnum(detailContract.leaseMethod, LEASE_METHOD_VI)}</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="mt-0.5">{viEnum(detailContract.status, WORKFLOW_STATUS_VI)}</div></div>
            <div><span className="text-slate-500">Thời hạn:</span><div className="mt-0.5">{detailContract.startDate} → {detailContract.endDate}</div></div>
            <div><span className="text-slate-500">Giá trị hợp đồng:</span><div className="font-mono font-bold mt-0.5">{fmtVnd(detailContract.contractValue)}</div></div>
            <div><span className="text-slate-500">CP khấu hao / CP thẩm định:</span><div className="font-mono mt-0.5">{fmtVnd(detailContract.costDepreciation ?? 0)} / {fmtVnd(detailContract.costValuationAuction ?? 0)}</div></div>
            <div><span className="text-slate-500">CP quản lý / CP khác:</span><div className="font-mono mt-0.5">{fmtVnd(detailContract.costManagement ?? 0)} / {fmtVnd(detailContract.costOther ?? 0)}</div></div>
            <div><span className="text-slate-500">Tổng chi phí hợp lý:</span><div className="font-mono mt-0.5">{fmtVnd(detailContract.totalOperatingCosts)}</div></div>
            <div><span className="text-slate-500">Doanh thu thuần (04/CKTS):</span><div className="font-mono font-bold text-emerald-700 mt-0.5">{fmtVnd(detailContract.netRevenue)}</div></div>
            {detailContract.lesseeAddedInvestmentValue > 0 && (
              <div className="col-span-2"><span className="text-slate-500">Giá trị bên thuê đầu tư thêm khi đóng HĐ:</span><div className="font-mono font-bold text-[#0B3D91] mt-0.5">{fmtVnd(detailContract.lesseeAddedInvestmentValue)}</div></div>
            )}
          </div>
        </Modal>
      )}

      {editContract && (
        <Modal title={`Sửa hợp đồng khai thác: ${editContract.contractNo}`} onClose={() => setEditContract(null)}>
          <form onSubmit={handleUpdateContract} className="space-y-3 text-sm">
            <div><label className="block text-xs font-semibold mb-1">Tên đối tác *</label><input required value={editCPartner} onChange={(e) => setEditCPartner(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold mb-1">Hình thức cho thuê</label>
                <select value={editCMethod} onChange={(e) => setEditCMethod(e.target.value as 'DIRECT_LEASE' | 'AUCTION')} className="w-full px-3 py-2 border rounded-lg bg-white">
                  <option value="DIRECT_LEASE">Trực tiếp (&lt;30 ngày / &lt;50tr)</option>
                  <option value="AUCTION">Đấu giá cho thuê</option>
                </select>
              </div>
              <div><label className="block text-xs font-semibold mb-1">Giá trị HĐ (VNĐ) *</label><input type="number" min={0} required value={editCValue} onChange={(e) => setEditCValue(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div><label className="block text-xs font-semibold mb-1">Ngày bắt đầu</label><input type="date" required value={editCStart} onChange={(e) => setEditCStart(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">Ngày kết thúc</label><input type="date" required value={editCEnd} onChange={(e) => setEditCEnd(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div><label className="block text-xs font-semibold mb-1">CP Khấu hao (VNĐ)</label><input type="number" min={0} required value={editCCostDep} onChange={(e) => setEditCCostDep(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">CP Thẩm định/Đấu giá (VNĐ)</label><input type="number" min={0} required value={editCCostVal} onChange={(e) => setEditCCostVal(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">CP Quản lý (VNĐ)</label><input type="number" min={0} required value={editCCostMgmt} onChange={(e) => setEditCCostMgmt(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">CP Hợp lý khác (VNĐ)</label><input type="number" min={0} required value={editCCostOther} onChange={(e) => setEditCCostOther(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditContract(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {extendContract && (
        <Modal
          title={`Gia hạn hợp đồng: ${extendContract.contractNo}`}
          subtitle={`${extendContract.assetCode} — ${extendContract.partnerName}`}
          onClose={() => setExtendContract(null)}
        >
          <form onSubmit={handleExtendContract} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày kết thúc mới *</label>
              <input
                type="date"
                required
                value={extendEndDate}
                onChange={(e) => setExtendEndDate(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Giá trị hợp đồng mới (VNĐ) *</label>
              <input
                type="number"
                min={0}
                required
                value={extendValue}
                onChange={(e) => setExtendValue(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setExtendContract(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Xác nhận gia hạn</button>
            </div>
          </form>
        </Modal>
      )}

      {closeContract && (
        <Modal
          title={`Thanh lý / Đóng hợp đồng: ${closeContract.contractNo}`}
          subtitle={`${closeContract.assetCode} — ${closeContract.assetName}`}
          onClose={() => setCloseContract(null)}
        >
          <form onSubmit={handleCloseContract} className="space-y-3 text-sm">
            <div className="p-3 rounded-lg bg-slate-50 border border-slate-200 text-xs text-slate-600">
              Khi đóng hợp đồng, hệ thống sẽ hoàn tất trạng thái hợp đồng, mở khóa điều chuyển tài sản (BR-05) và ghi nhận giá trị bên thuê đầu tư thêm (nếu có) theo Điều 20.2.d & Điều 24.5.
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Giá trị bên thuê đầu tư thêm (VNĐ) *</label>
              <input
                type="number"
                min={0}
                required
                value={closeAddedInvestment}
                onChange={(e) => setCloseAddedInvestment(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setCloseContract(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg cursor-pointer">Xác nhận đóng hợp đồng</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
