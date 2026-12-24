import React, { useEffect, useState } from 'react';
import { AlertTriangle, CheckCircle2, ClipboardCheck, Eye, FileDown, Pencil, ShieldAlert, Trash2, UserCheck, Wrench } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { INCIDENT_SEVERITY_VI, MAINTENANCE_TYPE_VI, WORKFLOW_STATUS_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { QrScannerBox } from '../components/QrScannerBox';
import { Modal } from '../components/DetailModal';
import type { AssetItem, AssignableUserItem } from '../types/api';

interface MaintenanceTicket {
  id: string;
  formCode: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  managingUnitName: string;
  maintenanceType: string;
  issueDescription: string;
  resolutionNote?: string;
  actualCost: number;
  isRecoveryInitiative: boolean;
  isUnrepairable: boolean;
  status: string;
  reportedByName: string;
  ineffectiveRepairAlert: boolean;
  createdAt: string;
  completedAt?: string;
  assignedTechnicianId?: string | null;
  assignedTechnicianName?: string | null;
  technicianReportNote?: string | null;
  technicianSuggestsUnrepairable?: boolean;
  technicianSubmittedAt?: string | null;
}

interface IncidentReport {
  id: string;
  reportNo: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  assetUnitName: string;
  reporterName: string;
  isCrossUnitReport: boolean;
  severity: string;
  description: string;
  photoUrl?: string;
  resolutionNote?: string;
  status: string;
  replacementAssetId?: string;
  createdAt: string;
  resolvedAt?: string;
}

const fmtVnd = (n: number) => `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;

export function MaintenanceIncidentsPage() {
  const { user, hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const canResolve = hasRole('INFRA_IT_ADMIN', 'FINANCE_STAFF', 'RECTOR');
  const canMutateOps = hasRole(
    'INFRA_IT_ADMIN',
    'RECTOR',
    'FINANCE_STAFF',
    'LAB_COORD',
    'UNIT_MANAGER',
    'ASSET_TECHNICIAN',
    'STAFF',
    'GATE_SECURITY'
  );
  const [tab, setTab] = useState<'maintenance' | 'incidents'>('maintenance');

  const [tickets, setTickets] = useState<MaintenanceTicket[]>([]);
  const [incidents, setIncidents] = useState<IncidentReport[]>([]);
  const [assets, setAssets] = useState<AssetItem[]>([]);
  const [technicians, setTechnicians] = useState<AssignableUserItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Maintenance create form
  const [mAssetId, setMAssetId] = useState('');
  const [mType, setMType] = useState('REPAIR_01_BTBDSC');
  const [mDesc, setMDesc] = useState('');

  // Maintenance detail, edit, assign, technician-submit & complete modal
  const [detailTicket, setDetailTicket] = useState<MaintenanceTicket | null>(null);
  const [editTicket, setEditTicket] = useState<MaintenanceTicket | null>(null);
  const [editMType, setEditMType] = useState('REPAIR_01_BTBDSC');
  const [editMDesc, setEditMDesc] = useState('');
  const [assignModal, setAssignModal] = useState<{ ticket: MaintenanceTicket; mode: 'accept' | 'assign' } | null>(null);
  const [assignTechId, setAssignTechId] = useState('');
  const [techSubmitModal, setTechSubmitModal] = useState<MaintenanceTicket | null>(null);
  const [techNote, setTechNote] = useState('');
  const [techRecovery, setTechRecovery] = useState(false);
  const [techUnrepairable, setTechUnrepairable] = useState(false);
  const [completeTicketModal, setCompleteTicketModal] = useState<MaintenanceTicket | null>(null);
  const [completeCost, setCompleteCost] = useState('0');
  const [completeNote, setCompleteNote] = useState('');
  const [completeRecovery, setCompleteRecovery] = useState(false);
  const [completeUnrepairable, setCompleteUnrepairable] = useState(false);

  // Incident QR form
  const [incAsset, setIncAsset] = useState<AssetItem | null>(null);
  const [incSeverity, setIncSeverity] = useState('DAMAGED');
  const [incDesc, setIncDesc] = useState('');

  // Incident detail, edit & resolve modal
  const [detailInc, setDetailInc] = useState<IncidentReport | null>(null);
  const [editInc, setEditInc] = useState<IncidentReport | null>(null);
  const [editIncSeverity, setEditIncSeverity] = useState('DAMAGED');
  const [editIncDesc, setEditIncDesc] = useState('');
  const [resolveIncModal, setResolveIncModal] = useState<IncidentReport | null>(null);
  const [resCompType, setResCompType] = useState<'NONE_FORCE_MAJEURE' | 'CASH_COMPENSATION' | 'IN_KIND_REPLACEMENT'>('NONE_FORCE_MAJEURE');
  const [resCompAmount, setResCompAmount] = useState('0');
  const [resNote, setResNote] = useState('');
  const [resRepCode, setResRepCode] = useState('');
  const [resRepName, setResRepName] = useState('');

  const loadData = async () => {
    try {
      const [tRes, iRes, aRes] = await Promise.all([
        api.get<MaintenanceTicket[]>('/maintenance-tickets'),
        api.get<IncidentReport[]>('/incidents'),
        api.get<AssetItem[]>('/assets'),
      ]);
      setTickets(tRes.data);
      setIncidents(iRes.data);
      setAssets(aRes.data);
      if (!mAssetId && aRes.data.length > 0) setMAssetId(aRes.data[0].id);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<MaintenanceTicket[]>('/maintenance-tickets'),
      api.get<IncidentReport[]>('/incidents'),
      api.get<AssetItem[]>('/assets'),
      isAdmin ? api.get<AssignableUserItem[]>('/maintenance-tickets/technicians') : Promise.resolve({ data: [] as AssignableUserItem[] }),
    ])
      .then(([tRes, iRes, aRes, techRes]) => {
        if (!active) return;
        setTickets(tRes.data);
        setIncidents(iRes.data);
        setAssets(aRes.data);
        if (isAdmin) setTechnicians(techRes.data);
        if (aRes.data.length > 0) setMAssetId(aRes.data[0].id);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, [isAdmin]);

  const handleCreateTicket = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.post('/maintenance-tickets', { assetId: mAssetId, maintenanceType: mType, issueDescription: mDesc });
      setMDesc('');
      setNotice('Đã lập Phiếu đề nghị sửa chữa (Biểu mẫu 01/BTBDSC) gửi Phòng HT&CNTT.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditTicket = (t: MaintenanceTicket) => {
    setEditTicket(t);
    setEditMType(t.maintenanceType);
    setEditMDesc(t.issueDescription);
  };

  const handleUpdateTicket = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editTicket) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/maintenance-tickets/${editTicket.id}`, { maintenanceType: editMType, issueDescription: editMDesc });
      setEditTicket(null);
      setNotice(`Đã cập nhật phiếu bảo trì ${editTicket.formCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteTicket = async (t: MaintenanceTicket) => {
    if (!window.confirm(`Xác nhận hủy/xóa phiếu bảo trì ${t.formCode}?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/maintenance-tickets/${t.id}`);
      setNotice(`Đã xóa phiếu bảo trì ${t.formCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openAssignModal = (ticket: MaintenanceTicket, mode: 'accept' | 'assign') => {
    setAssignModal({ ticket, mode });
    setAssignTechId(ticket.assignedTechnicianId ?? technicians[0]?.userId ?? '');
  };

  const handleConfirmAcceptOrAssign = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!assignModal) return;
    setError(null);
    setNotice(null);
    try {
      if (assignModal.mode === 'accept') {
        await api.post(`/maintenance-tickets/${assignModal.ticket.id}/accept`, {
          assignedTechnicianId: assignTechId || null,
        });
        setNotice(`Đã tiếp nhận phiếu ${assignModal.ticket.formCode}${assignTechId ? ' & phân công kỹ thuật viên' : ''}.`);
      } else {
        if (!assignTechId) {
          setError('Vui lòng chọn kỹ thuật viên để phân công.');
          return;
        }
        await api.post(`/maintenance-tickets/${assignModal.ticket.id}/assign`, {
          assignedTechnicianId: assignTechId,
        });
        setNotice(`Đã phân công kỹ thuật viên xử lý phiếu ${assignModal.ticket.formCode}.`);
      }
      setAssignModal(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openTechSubmitModal = (t: MaintenanceTicket) => {
    setTechSubmitModal(t);
    setTechNote(t.technicianReportNote ?? '');
    setTechRecovery(t.isRecoveryInitiative);
    setTechUnrepairable(Boolean(t.technicianSuggestsUnrepairable));
  };

  const handleTechSubmit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!techSubmitModal) return;
    setError(null);
    setNotice(null);
    try {
      await api.post(`/maintenance-tickets/${techSubmitModal.id}/technician-submit`, {
        technicianReportNote: techNote.trim(),
        isRecoveryInitiative: techRecovery,
        suggestsUnrepairable: techUnrepairable,
      });
      setTechSubmitModal(null);
      setNotice(`Đã gửi báo cáo kỹ thuật cho phiếu ${techSubmitModal.formCode} — chờ Phòng HT&CNTT nghiệm thu.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openCompleteTicketModal = (t: MaintenanceTicket) => {
    setCompleteTicketModal(t);
    setCompleteCost('0');
    setCompleteNote(t.technicianReportNote ? `Nghiệm thu theo báo cáo KTV: ${t.technicianReportNote}` : 'Đã nghiệm thu hoàn tất sửa chữa');
    setCompleteRecovery(t.isRecoveryInitiative);
    setCompleteUnrepairable(Boolean(t.technicianSuggestsUnrepairable));
  };

  const handleCompleteTicket = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!completeTicketModal) return;
    setError(null);
    setNotice(null);
    try {
      await api.post(`/maintenance-tickets/${completeTicketModal.id}/complete`, {
        actualCost: Math.max(0, Number(completeCost) || 0),
        resolutionNote: completeNote.trim(),
        isRecoveryInitiative: completeRecovery,
        isUnrepairable: completeUnrepairable,
      });
      setNotice(`Đã nghiệm thu hoàn tất phiếu ${completeTicketModal.formCode}.`);
      setCompleteTicketModal(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDownloadForm01Pdf = async (t: MaintenanceTicket) => {
    setError(null);
    try {
      const res = await api.get(`/maintenance-tickets/${t.id}/pdf`, { responseType: 'blob' });
      const url = window.URL.createObjectURL(new Blob([res.data], { type: 'application/pdf' }));
      const a = document.createElement('a');
      a.href = url;
      a.download = `${t.formCode.replace(/\//g, '_')}.pdf`;
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleLookupQrForIncident = async (qr: string) => {
    setError(null);
    try {
      const { data } = await api.get<AssetItem>(`/assets/by-qr/${encodeURIComponent(qr)}`);
      setIncAsset(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleSubmitIncident = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!incAsset) return;
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<IncidentReport>('/incidents', {
        assetId: incAsset.id,
        severity: incSeverity,
        description: incDesc,
      });
      setIncDesc('');
      setIncAsset(null);
      setNotice(
        data.isCrossUnitReport
          ? `Đã gửi Báo sự cố QR XUYÊN ĐƠN VỊ (${data.reportNo}) về Phòng HT&CNTT & CC Trưởng đơn vị chủ quản (Điều 30.3)!`
          : `Đã ghi nhận báo cáo sự cố ${data.reportNo}.`
      );
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditIncident = (i: IncidentReport) => {
    setEditInc(i);
    setEditIncSeverity(i.severity);
    setEditIncDesc(i.description);
  };

  const handleUpdateIncident = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editInc) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/incidents/${editInc.id}`, { severity: editIncSeverity, description: editIncDesc, photoUrl: editInc.photoUrl ?? null });
      setEditInc(null);
      setNotice(`Đã cập nhật báo cáo sự cố ${editInc.reportNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteIncident = async (i: IncidentReport) => {
    if (!window.confirm(`Xác nhận xóa báo cáo sự cố ${i.reportNo}?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/incidents/${i.id}`);
      setNotice(`Đã xóa báo cáo sự cố ${i.reportNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openResolveIncidentModal = (inc: IncidentReport) => {
    setResolveIncModal(inc);
    setResCompType('NONE_FORCE_MAJEURE');
    setResCompAmount('0');
    setResNote('Đã xác minh và xử lý hồ sơ sự cố');
    setResRepCode(`BT-${inc.assetCode}`);
    setResRepName(`Thiết bị bồi thường thay ${inc.assetName}`);
  };

  const handleResolveIncident = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!resolveIncModal) return;
    setError(null);
    setNotice(null);
    const isForceMajeure = resCompType === 'NONE_FORCE_MAJEURE';
    try {
      await api.post(`/incidents/${resolveIncModal.id}/resolve`, {
        isForceMajeure,
        compensationType: resCompType,
        compensationAmount: isForceMajeure ? 0 : Math.max(0, Number(resCompAmount) || 0),
        resolutionNote: resNote.trim(),
        replacementAssetCode: resCompType === 'IN_KIND_REPLACEMENT' ? resRepCode.trim() || null : null,
        replacementAssetName: resCompType === 'IN_KIND_REPLACEMENT' ? resRepName.trim() || null : null,
      });
      setNotice(`Đã xử lý xong báo cáo sự cố ${resolveIncModal.reportNo}.`);
      setResolveIncModal(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-xl font-bold text-slate-900">Bảo trì (01/BTBDSC) & Báo sự cố QR Xuyên đơn vị</h1>
          <p className="text-sm text-slate-500 mt-0.5">WF-03 (Phiếu sửa chữa 01/BTBDSC + Xuất PDF) · WF-07 (Báo sự cố QR xuyên đơn vị Điều 30.3).</p>
        </div>
        <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
          <button onClick={() => setTab('maintenance')} className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'maintenance' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Wrench className="w-4 h-4 shrink-0" /> Phiếu 01/BTBDSC ({tickets.length})
          </button>
          <button onClick={() => setTab('incidents')} className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'incidents' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <ShieldAlert className="w-4 h-4 shrink-0" /> Sự cố QR ({incidents.length})
          </button>
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {tab === 'maintenance' ? (
        <div className="space-y-5">
          {canMutateOps && (
            <form onSubmit={handleCreateTicket} className="bg-white rounded-xl border border-slate-200 p-5 grid grid-cols-1 md:grid-cols-4 gap-3 items-end">
              <select value={mAssetId} onChange={(e) => setMAssetId(e.target.value)} className="px-3 py-2 text-sm border rounded-lg bg-white md:col-span-2">
                {assets.map((a) => <option key={a.id} value={a.id}>{a.assetCode} — {a.name}</option>)}
              </select>
              <select value={mType} onChange={(e) => setMType(e.target.value)} className="px-3 py-2 text-sm border rounded-lg bg-white">
                <option value="REPAIR_01_BTBDSC">Sửa chữa đột xuất (01/BTBDSC)</option>
                <option value="PREVENTIVE_OEM">Bảo dưỡng định kỳ NSX</option>
                <option value="FIRE_SAFETY_CHECK">Kiểm định PCCC / An ninh</option>
                <option value="UPGRADE">Nâng cấp chống xuống cấp</option>
              </select>
              <button type="submit" className="px-4 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg cursor-pointer">Lập phiếu 01/BTBDSC</button>
              <input required value={mDesc} onChange={(e) => setMDesc(e.target.value)} placeholder="Mô tả chi tiết tình trạng hư hỏng / hạng mục bảo trì..." className="px-3 py-2 text-sm border rounded-lg md:col-span-4" />
            </form>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Số phiếu</th>
                  <th className="px-4 py-3">Thiết bị & Mô tả</th>
                  <th className="px-4 py-3 text-right">Chi phí</th>
                  <th className="px-4 py-3">Trạng thái</th>
                  <th className="px-4 py-3 text-right">Thao tác / In PDF</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {tickets.map((t) => (
                  <tr key={t.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{t.formCode}</td>
                    <td className="px-4 py-3 min-w-[260px]">
                      <div className="font-medium flex items-center gap-1.5 flex-wrap">
                        <span>{t.assetCode} — {t.assetName}</span>
                        {t.isRecoveryInitiative && <span className="inline-flex items-center whitespace-nowrap shrink-0 px-2 py-0.5 text-[10px] font-bold bg-teal-100 text-teal-800 rounded-full">SÁNG KIẾN PHỤC HỒI (Đ.36)</span>}
                        {t.ineffectiveRepairAlert && <span className="inline-flex items-center whitespace-nowrap shrink-0 gap-0.5 px-2 py-0.5 text-[10px] font-bold bg-rose-100 text-rose-700 rounded-full"><AlertTriangle className="w-3 h-3 shrink-0" /> SỬA KHÔNG HIỆU QUẢ</span>}
                      </div>
                      <div className="text-xs text-slate-500 mt-0.5">{t.issueDescription}</div>
                      {t.assignedTechnicianName && (
                        <div className="text-[11px] text-teal-700 mt-1 flex items-center gap-1.5 flex-wrap">
                          <span>KTV phụ trách: <strong>{t.assignedTechnicianName}</strong></span>
                          {t.technicianSubmittedAt && (
                            <span className="inline-flex items-center px-2 py-0.5 text-[10px] font-bold bg-emerald-100 text-emerald-800 rounded-full">
                              KTV ĐÃ BÁO CÁO
                            </span>
                          )}
                        </div>
                      )}
                    </td>
                    <td className="px-4 py-3 text-right font-mono text-xs font-semibold whitespace-nowrap tabular-nums">{fmtVnd(t.actualCost)}</td>
                    <td className="px-4 py-3 whitespace-nowrap"><span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-blue-50 text-[#0B3D91] border border-blue-200 rounded-full">{viEnum(t.status, WORKFLOW_STATUS_VI)}</span></td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setDetailTicket(t)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {canMutateOps && t.status === 'PENDING_REVIEW' && (
                          <>
                            <button onClick={() => openEditTicket(t)} title="Sửa phiếu" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void handleDeleteTicket(t)} title="Xóa phiếu" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
                          </>
                        )}
                        {isAdmin && t.status === 'PENDING_REVIEW' && (
                          <button onClick={() => openAssignModal(t, 'accept')} className="px-2.5 py-1 text-xs font-semibold bg-amber-600 text-white rounded-lg cursor-pointer">Tiếp nhận</button>
                        )}
                        {isAdmin && t.status === 'APPROVED' && (
                          <button onClick={() => openAssignModal(t, 'assign')} title="Phân công / đổi KTV" className="px-2 py-1 text-xs font-semibold bg-teal-50 text-teal-800 border border-teal-200 rounded-lg inline-flex items-center gap-1 cursor-pointer">
                            <UserCheck className="w-3.5 h-3.5" /> KTV
                          </button>
                        )}
                        {t.status === 'APPROVED' && (isAdmin || (user?.id && t.assignedTechnicianId === user.id)) && (
                          <button onClick={() => openTechSubmitModal(t)} className="px-2.5 py-1 text-xs font-semibold bg-teal-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer">
                            <ClipboardCheck className="w-3.5 h-3.5" /> Báo cáo KTV
                          </button>
                        )}
                        {isAdmin && t.status === 'APPROVED' && (
                          <button onClick={() => openCompleteTicketModal(t)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg cursor-pointer">Nghiệm thu</button>
                        )}
                        <button onClick={() => void handleDownloadForm01Pdf(t)} title="Xuất PDF Biểu mẫu 01/BTBDSC" className="px-2.5 py-1 text-xs font-semibold bg-slate-100 hover:bg-slate-200 text-slate-700 rounded-lg inline-flex items-center gap-1 cursor-pointer">
                          <FileDown className="w-3.5 h-3.5" /> PDF
                        </button>
                      </div>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>
      ) : (
        <div className="space-y-5">
          {canMutateOps && (
            <div className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
              <div className="text-sm font-bold text-slate-900">Quét QR Báo sự cố / Mất mát / Bất thường (Hỗ trợ xuyên đơn vị — Điều 30.3)</div>
              <QrScannerBox onScan={(qr) => void handleLookupQrForIncident(qr)} />
              {incAsset && (
                <form onSubmit={handleSubmitIncident} className="p-4 rounded-xl bg-amber-50/70 border border-amber-200 space-y-3">
                  <div className="text-xs text-amber-900">
                    <strong>Thiết bị vừa quét:</strong> {incAsset.assetCode} — {incAsset.name} (Đơn vị quản lý: <strong>{incAsset.managingUnitName}</strong>).
                    <br /><em>Lưu ý Điều 30.3 QĐ 686: Vui lòng giữ nguyên hiện trường và gửi báo cáo ngay về Phòng HT&CNTT.</em>
                  </div>
                  <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
                    <select value={incSeverity} onChange={(e) => setIncSeverity(e.target.value)} className="px-3 py-2 text-sm border rounded-lg bg-white">
                      <option value="DAMAGED">Hư hỏng bất thường</option>
                      <option value="ABNORMAL_SIGN">Dấu hiệu bất thường / Mất an toàn</option>
                      <option value="LOST">Bị mất tài sản</option>
                      <option value="DESTROYED_DISASTER">Hủy hoại do thiên tai / hỏa hoạn</option>
                    </select>
                    <input required value={incDesc} onChange={(e) => setIncDesc(e.target.value)} placeholder="Mô tả hiện trường sự cố..." className="px-3 py-2 text-sm border rounded-lg bg-white md:col-span-2" />
                  </div>
                  <button type="submit" className="px-4 py-2 bg-rose-600 text-white text-sm font-semibold rounded-lg cursor-pointer">Gửi báo cáo sự cố ngay</button>
                </form>
              )}
            </div>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã sự cố</th>
                  <th className="px-4 py-3">Thiết bị & Mô tả</th>
                  <th className="px-4 py-3">Người báo</th>
                  <th className="px-4 py-3">Trạng thái</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {incidents.length === 0 ? (
                  <tr><td colSpan={5} className="px-4 py-8 text-center text-slate-400">Chưa có báo cáo sự cố nào.</td></tr>
                ) : (
                  incidents.map((i) => (
                    <tr key={i.id} className="hover:bg-slate-50/70 transition-colors">
                      <td className="px-4 py-3 font-mono font-semibold text-rose-700 whitespace-nowrap">{i.reportNo}</td>
                      <td className="px-4 py-3 min-w-[260px]">
                        <div className="font-medium flex items-center gap-1.5 flex-wrap">
                          <span>{i.assetCode} — {i.assetName}</span>
                          {i.isCrossUnitReport && <span className="inline-flex items-center whitespace-nowrap shrink-0 px-2 py-0.5 text-[10px] font-bold bg-amber-100 text-amber-800 rounded-full">XUYÊN ĐƠN VỊ (Đ.30.3)</span>}
                        </div>
                        <div className="text-xs text-slate-500 mt-0.5">{viEnum(i.severity, INCIDENT_SEVERITY_VI)} · {i.description}</div>
                      </td>
                      <td className="px-4 py-3 text-xs whitespace-nowrap">{i.reporterName}</td>
                      <td className="px-4 py-3 whitespace-nowrap"><span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-slate-100 text-slate-700 border border-slate-200 rounded-full">{viEnum(i.status, WORKFLOW_STATUS_VI)}</span></td>
                      <td className="px-4 py-3 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1">
                          <button onClick={() => setDetailInc(i)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                          {canMutateOps && i.status === 'PENDING_REVIEW' && (
                            <>
                              <button onClick={() => openEditIncident(i)} title="Sửa báo cáo" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                              <button onClick={() => void handleDeleteIncident(i)} title="Xóa báo cáo" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
                            </>
                          )}
                          {canResolve && i.status !== 'COMPLETED' && (
                            <button onClick={() => openResolveIncidentModal(i)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer">
                              <CheckCircle2 className="w-3.5 h-3.5" /> Xử lý / Bồi thường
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

      {detailTicket && (
        <Modal title={`Chi tiết phiếu bảo trì: ${detailTicket.formCode}`} subtitle={`${detailTicket.assetCode} — ${detailTicket.assetName}`} onClose={() => setDetailTicket(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Loại bảo trì:</span><div className="font-semibold mt-0.5">{viEnum(detailTicket.maintenanceType, MAINTENANCE_TYPE_VI)}</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="font-semibold text-[#0B3D91] mt-0.5">{viEnum(detailTicket.status, WORKFLOW_STATUS_VI)}</div></div>
            <div><span className="text-slate-500">Đơn vị quản lý:</span><div className="mt-0.5">{detailTicket.managingUnitName}</div></div>
            <div><span className="text-slate-500">Người đề xuất:</span><div className="mt-0.5">{detailTicket.reportedByName}</div></div>
            <div><span className="text-slate-500">Chi phí thực tế:</span><div className="font-mono font-bold mt-0.5">{fmtVnd(detailTicket.actualCost)}</div></div>
            <div><span className="text-slate-500">Ngày lập:</span><div className="mt-0.5">{new Date(detailTicket.createdAt).toLocaleString('vi-VN')}</div></div>
            <div className="col-span-2"><span className="text-slate-500">Kỹ thuật viên được phân công:</span><div className="font-semibold text-teal-700 mt-0.5">{detailTicket.assignedTechnicianName ?? 'Chưa phân công'}</div></div>
          </div>
          <div className="text-xs space-y-1.5">
            <div><strong>Mô tả hư hỏng / đề xuất:</strong> {detailTicket.issueDescription}</div>
            {detailTicket.technicianReportNote && (
              <div className="p-2.5 rounded-lg bg-teal-50 border border-teal-200 text-teal-900">
                <strong>Báo cáo kỹ thuật từ KTV:</strong> {detailTicket.technicianReportNote}
                {detailTicket.technicianSuggestsUnrepairable && <span className="ml-1 font-bold text-rose-700">(Đề xuất không sửa được / chuyển thanh lý)</span>}
              </div>
            )}
            {detailTicket.resolutionNote && <div><strong>Kết quả nghiệm thu (HT&CNTT):</strong> {detailTicket.resolutionNote}</div>}
          </div>
        </Modal>
      )}

      {assignModal && (
        <Modal
          title={assignModal.mode === 'accept' ? `Tiếp nhận & Phân công KTV: ${assignModal.ticket.formCode}` : `Phân công KTV xử lý: ${assignModal.ticket.formCode}`}
          subtitle={`${assignModal.ticket.assetCode} — ${assignModal.ticket.assetName}`}
          onClose={() => setAssignModal(null)}
        >
          <form onSubmit={handleConfirmAcceptOrAssign} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">
                Chọn Kỹ thuật viên trực tiếp thực hiện {assignModal.mode === 'assign' ? '*' : '(có thể phân công ngay hoặc sau)'}
              </label>
              <select
                value={assignTechId}
                onChange={(e) => setAssignTechId(e.target.value)}
                required={assignModal.mode === 'assign'}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white"
              >
                {assignModal.mode === 'accept' && <option value="">-- Chưa phân công ngay --</option>}
                {technicians.map((u) => (
                  <option key={u.userId} value={u.userId}>{u.employeeCode} — {u.fullName} ({u.unitName})</option>
                ))}
              </select>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setAssignModal(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">
                {assignModal.mode === 'accept' ? 'Xác nhận tiếp nhận' : 'Lưu phân công KTV'}
              </button>
            </div>
          </form>
        </Modal>
      )}

      {techSubmitModal && (
        <Modal
          title={`Báo cáo kết quả kỹ thuật (KTV): ${techSubmitModal.formCode}`}
          subtitle={`${techSubmitModal.assetCode} — ${techSubmitModal.assetName}`}
          onClose={() => setTechSubmitModal(null)}
        >
          <form onSubmit={handleTechSubmit} className="space-y-3 text-sm">
            <div className="p-2.5 rounded-lg bg-blue-50 text-xs text-[#0B3D91]">
              Sau khi KTV gửi báo cáo kỹ thuật, Phòng HT&amp;CNTT sẽ kiểm tra nghiệm thu, chốt chi phí thực tế và đóng phiếu (SoD).
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Kết quả kiểm tra / khắc phục kỹ thuật *</label>
              <textarea
                required
                rows={3}
                value={techNote}
                onChange={(e) => setTechNote(e.target.value)}
                placeholder="Ghi rõ linh kiện đã thay thế, tình trạng sau sửa chữa..."
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div className="space-y-2 p-3 rounded-lg bg-slate-50 border border-slate-200 text-xs">
              <label className="flex items-center gap-2 cursor-pointer">
                <input type="checkbox" checked={techRecovery} onChange={(e) => setTechRecovery(e.target.checked)} />
                <span>Đề xuất ghi nhận Sáng kiến phục hồi thiết bị (Điều 36.1)</span>
              </label>
              <label className="flex items-center gap-2 cursor-pointer">
                <input type="checkbox" checked={techUnrepairable} onChange={(e) => setTechUnrepairable(e.target.checked)} />
                <span>Kiến nghị không thể sửa chữa (đề xuất HT&amp;CNTT xem xét thanh lý)</span>
              </label>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setTechSubmitModal(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-teal-600 hover:bg-teal-700 text-white rounded-lg cursor-pointer">Gửi báo cáo kỹ thuật</button>
            </div>
          </form>
        </Modal>
      )}

      {editTicket && (
        <Modal title={`Sửa phiếu bảo trì: ${editTicket.formCode}`} onClose={() => setEditTicket(null)}>
          <form onSubmit={handleUpdateTicket} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Loại bảo trì</label>
              <select value={editMType} onChange={(e) => setEditMType(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                <option value="REPAIR_01_BTBDSC">Sửa chữa đột xuất (01/BTBDSC)</option>
                <option value="PREVENTIVE_OEM">Bảo dưỡng định kỳ NSX</option>
                <option value="FIRE_SAFETY_CHECK">Kiểm định PCCC / An ninh</option>
                <option value="UPGRADE">Nâng cấp chống xuống cấp</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mô tả tình trạng hư hỏng *</label>
              <textarea required rows={3} value={editMDesc} onChange={(e) => setEditMDesc(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditTicket(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {detailInc && (
        <Modal title={`Chi tiết báo cáo sự cố: ${detailInc.reportNo}`} subtitle={`${detailInc.assetCode} — ${detailInc.assetName}`} onClose={() => setDetailInc(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Mức độ sự cố:</span><div className="font-semibold text-rose-700 mt-0.5">{viEnum(detailInc.severity, INCIDENT_SEVERITY_VI)}</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="font-semibold mt-0.5">{viEnum(detailInc.status, WORKFLOW_STATUS_VI)}</div></div>
            <div><span className="text-slate-500">Đơn vị sở hữu TS:</span><div className="mt-0.5">{detailInc.assetUnitName}</div></div>
            <div><span className="text-slate-500">Người báo cáo:</span><div className="mt-0.5">{detailInc.reporterName} {detailInc.isCrossUnitReport ? '(Xuyên đơn vị)' : ''}</div></div>
            <div><span className="text-slate-500">Thời điểm báo:</span><div className="mt-0.5">{new Date(detailInc.createdAt).toLocaleString('vi-VN')}</div></div>
            <div><span className="text-slate-500">Thời điểm xử lý:</span><div className="mt-0.5">{detailInc.resolvedAt ? new Date(detailInc.resolvedAt).toLocaleString('vi-VN') : 'Chưa xử lý'}</div></div>
          </div>
          <div className="text-xs space-y-1.5">
            <div><strong>Mô tả hiện trường:</strong> {detailInc.description}</div>
            {detailInc.resolutionNote && <div><strong>Ghi chú xử lý / bồi thường:</strong> {detailInc.resolutionNote}</div>}
          </div>
        </Modal>
      )}

      {editInc && (
        <Modal title={`Sửa báo cáo sự cố: ${editInc.reportNo}`} onClose={() => setEditInc(null)}>
          <form onSubmit={handleUpdateIncident} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mức độ sự cố</label>
              <select value={editIncSeverity} onChange={(e) => setEditIncSeverity(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                <option value="DAMAGED">Hư hỏng bất thường</option>
                <option value="ABNORMAL_SIGN">Dấu hiệu bất thường / Mất an toàn</option>
                <option value="LOST">Bị mất tài sản</option>
                <option value="DESTROYED_DISASTER">Hủy hoại do thiên tai / hỏa hoạn</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mô tả hiện trường *</label>
              <textarea required rows={3} value={editIncDesc} onChange={(e) => setEditIncDesc(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditInc(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {completeTicketModal && (
        <Modal
          title={`Nghiệm thu phiếu bảo trì: ${completeTicketModal.formCode}`}
          subtitle={`${completeTicketModal.assetCode} — ${completeTicketModal.assetName}`}
          onClose={() => setCompleteTicketModal(null)}
        >
          <form onSubmit={handleCompleteTicket} className="space-y-3 text-sm">
            {completeTicketModal.technicianReportNote && (
              <div className="p-3 rounded-lg bg-teal-50 border border-teal-200 text-xs text-teal-900 space-y-1">
                <div className="font-bold">Báo cáo kỹ thuật từ KTV ({completeTicketModal.assignedTechnicianName ?? 'KTV'}):</div>
                <div>{completeTicketModal.technicianReportNote}</div>
                {completeTicketModal.technicianSuggestsUnrepairable && (
                  <div className="font-semibold text-rose-700">⚠ KTV kiến nghị thiết bị không sửa được (đề xuất thanh lý).</div>
                )}
              </div>
            )}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Chi phí sửa chữa thực tế (VNĐ) *</label>
              <input
                type="number"
                min={0}
                required
                value={completeCost}
                onChange={(e) => setCompleteCost(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Kết quả nghiệm thu / Ghi chú *</label>
              <textarea
                required
                rows={3}
                value={completeNote}
                onChange={(e) => setCompleteNote(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div className="space-y-2 p-3 rounded-lg bg-slate-50 border border-slate-200 text-xs">
              <label className="flex items-center gap-2 cursor-pointer">
                <input
                  type="checkbox"
                  checked={completeRecovery}
                  onChange={(e) => setCompleteRecovery(e.target.checked)}
                />
                <span>Đánh dấu Sáng kiến phục hồi thiết bị cũ (đề xuất khen thưởng Điều 36.1)</span>
              </label>
              <label className="flex items-center gap-2 cursor-pointer">
                <input
                  type="checkbox"
                  checked={completeUnrepairable}
                  onChange={(e) => setCompleteUnrepairable(e.target.checked)}
                />
                <span>Không thể sửa chữa (đề xuất chuyển thanh lý / tiêu hủy)</span>
              </label>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setCompleteTicketModal(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg cursor-pointer">Xác nhận nghiệm thu</button>
            </div>
          </form>
        </Modal>
      )}

      {resolveIncModal && (
        <Modal
          title={`Xử lý / Bồi thường sự cố: ${resolveIncModal.reportNo}`}
          subtitle={`${resolveIncModal.assetCode} — ${resolveIncModal.assetName}`}
          onClose={() => setResolveIncModal(null)}
        >
          <form onSubmit={handleResolveIncident} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Phương án xử lý (Điều 30 / BR-20) *</label>
              <select
                value={resCompType}
                onChange={(e) => setResCompType(e.target.value as 'NONE_FORCE_MAJEURE' | 'CASH_COMPENSATION' | 'IN_KIND_REPLACEMENT')}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white"
              >
                <option value="NONE_FORCE_MAJEURE">Thiên tai / Bất khả kháng / Đóng hồ sơ không bồi thường</option>
                <option value="CASH_COMPENSATION">Bồi thường bằng tiền (mua sắm thay thế)</option>
                <option value="IN_KIND_REPLACEMENT">Bồi thường bằng hiện vật thay thế (BR-20)</option>
              </select>
            </div>

            {resCompType === 'CASH_COMPENSATION' && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Số tiền bồi thường (VNĐ) *</label>
                <input
                  type="number"
                  min={0}
                  required
                  value={resCompAmount}
                  onChange={(e) => setResCompAmount(e.target.value)}
                  className="w-full px-3 py-2 border border-slate-300 rounded-lg"
                />
              </div>
            )}

            {resCompType === 'IN_KIND_REPLACEMENT' && (
              <div className="p-3 rounded-lg bg-blue-50/60 border border-blue-200 space-y-2.5">
                <div className="grid grid-cols-1 sm:grid-cols-2 gap-2.5">
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">Mã tài sản thay thế *</label>
                    <input
                      required
                      value={resRepCode}
                      onChange={(e) => setResRepCode(e.target.value)}
                      className="w-full px-3 py-2 text-xs border border-slate-300 rounded-lg bg-white font-mono"
                    />
                  </div>
                  <div>
                    <label className="block text-xs font-semibold text-slate-700 mb-1">Giá trị / Nguyên giá TS thay thế (VNĐ) *</label>
                    <input
                      type="number"
                      min={0}
                      required
                      value={resCompAmount}
                      onChange={(e) => setResCompAmount(e.target.value)}
                      className="w-full px-3 py-2 text-xs border border-slate-300 rounded-lg bg-white"
                    />
                  </div>
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Tên tài sản thay thế *</label>
                  <input
                    required
                    value={resRepName}
                    onChange={(e) => setResRepName(e.target.value)}
                    className="w-full px-3 py-2 text-xs border border-slate-300 rounded-lg bg-white"
                  />
                </div>
              </div>
            )}

            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Ghi chú / Kết luận xử lý *</label>
              <textarea
                required
                rows={3}
                value={resNote}
                onChange={(e) => setResNote(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>

            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setResolveIncModal(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg cursor-pointer">Xác nhận xử lý</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
