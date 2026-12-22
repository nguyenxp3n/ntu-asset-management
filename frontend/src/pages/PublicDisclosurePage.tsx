import React, { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import { BookOpen, Eye, FileDown, FileSpreadsheet, Globe, Landmark, MessageSquarePlus, Pencil, Plus, ShieldCheck, Trash2 } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { CKTS_COLUMN_LABELS, FEEDBACK_STATUS_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { Modal } from '../components/DetailModal';
import type { PublicUnitOption } from '../types/api';

interface DisclosureData {
  formCode: string;
  formTitle: string;
  year: number;
  scopeTitle: string;
  totalRecords: number;
  totalValue: number;
  rows: Record<string, unknown>[];
}

interface RegulationDoc {
  id: string;
  docNumber: string;
  title: string;
  category: string;
  issuedDate: string;
  summary: string;
  fileUrl?: string | null;
}

interface FeedbackItem {
  id: string;
  submittedByName: string;
  submittedByCode: string;
  subject: string;
  content: string;
  status: string;
  responseNote?: string;
  createdAt: string;
  respondedAt?: string | null;
}

const FORMS = [
  { code: '01-CKTS', label: '01/CKTS — Hình thành TSC' },
  { code: '02-CKTS', label: '02/CKTS — Sử dụng TSC' },
  { code: '03-CKTS', label: '03/CKTS — Xử lý TSC' },
  { code: '04-CKTS', label: '04/CKTS — Khai thác TSC' },
];

const CURRENT_YEAR = new Date().getFullYear();
const YEAR_OPTIONS = [CURRENT_YEAR - 2, CURRENT_YEAR - 1, CURRENT_YEAR, CURRENT_YEAR + 1];

export function PublicDisclosurePage() {
  const { user, hasRole } = useAuth();
  const canManageRegs = hasRole('INFRA_IT_ADMIN', 'RECTOR');
  const [formCode, setFormCode] = useState('01-CKTS');
  const [year, setYear] = useState(CURRENT_YEAR);
  const [unitId, setUnitId] = useState('');
  const [publicUnits, setPublicUnits] = useState<PublicUnitOption[]>([]);
  const [data, setData] = useState<DisclosureData | null>(null);
  const [regs, setRegs] = useState<RegulationDoc[]>([]);
  const [feedbacks, setFeedbacks] = useState<FeedbackItem[]>([]);
  const [fbSubject, setFbSubject] = useState('');
  const [fbContent, setFbContent] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Regulation detail/create/edit
  const [detailReg, setDetailReg] = useState<RegulationDoc | null>(null);
  const [regForm, setRegForm] = useState<RegulationDoc | 'CREATE' | null>(null);
  const [rDocNo, setRDocNo] = useState('');
  const [rTitle, setRTitle] = useState('');
  const [rCategory, setRCategory] = useState('Quy chế NTU');
  const [rDate, setRDate] = useState(() => new Date().toISOString().slice(0, 10));
  const [rSummary, setRSummary] = useState('');

  // Feedback detail/edit
  const [detailFb, setDetailFb] = useState<FeedbackItem | null>(null);
  const [editFb, setEditFb] = useState<FeedbackItem | null>(null);
  const [editFbSubject, setEditFbSubject] = useState('');
  const [editFbContent, setEditFbContent] = useState('');

  const buildDisclosureQuery = (targetYear: number, targetUnitId: string) =>
    targetUnitId ? `year=${targetYear}&unitId=${encodeURIComponent(targetUnitId)}` : `year=${targetYear}`;

  const loadDisclosure = async () => {
    setError(null);
    const query = buildDisclosureQuery(year, unitId);
    try {
      const [dRes, rRes, uRes] = await Promise.all([
        api.get<DisclosureData>(`/public-disclosure/${formCode}?${query}`),
        api.get<RegulationDoc[]>('/regulations'),
        api.get<PublicUnitOption[]>('/public-disclosure/units'),
      ]);
      setData(dRes.data);
      setRegs(rRes.data);
      setPublicUnits(uRes.data);
      if (user) {
        const fRes = await api.get<FeedbackItem[]>('/feedbacks');
        setFeedbacks(fRes.data);
      }
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    const query = buildDisclosureQuery(year, unitId);
    Promise.all([
      api.get<DisclosureData>(`/public-disclosure/${formCode}?${query}`),
      api.get<RegulationDoc[]>('/regulations'),
      api.get<PublicUnitOption[]>('/public-disclosure/units'),
      user ? api.get<FeedbackItem[]>('/feedbacks') : Promise.resolve({ data: [] as FeedbackItem[] }),
    ])
      .then(([dRes, rRes, uRes, fRes]) => {
        if (!active) return;
        setData(dRes.data);
        setRegs(rRes.data);
        setPublicUnits(uRes.data);
        if (user) setFeedbacks(fRes.data);
        else setFeedbacks([]);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, [formCode, year, unitId, user]);

  const handleExport = async (format: 'excel' | 'pdf') => {
    setError(null);
    const query = buildDisclosureQuery(year, unitId);
    try {
      const res = await api.get(`/public-disclosure/${formCode}/export/${format}?${query}`, { responseType: 'blob' });
      const ext = format === 'excel' ? 'xlsx' : 'pdf';
      const url = window.URL.createObjectURL(new Blob([res.data]));
      const a = document.createElement('a');
      a.href = url;
      a.download = `NTU_${formCode}_${year}.${ext}`;
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openRegForm = (item: RegulationDoc | 'CREATE') => {
    setRegForm(item);
    if (item === 'CREATE') {
      setRDocNo('');
      setRTitle('');
      setRCategory('Quy chế NTU');
      setRDate(new Date().toISOString().slice(0, 10));
      setRSummary('');
    } else {
      setRDocNo(item.docNumber);
      setRTitle(item.title);
      setRCategory(item.category);
      setRDate(item.issuedDate);
      setRSummary(item.summary);
    }
  };

  const saveReg = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const payload = { docNumber: rDocNo, title: rTitle, category: rCategory, issuedDate: rDate, summary: rSummary, fileUrl: null };
      if (regForm === 'CREATE') {
        await api.post('/regulations', payload);
        setNotice(`Đã thêm văn bản ${rDocNo}.`);
      } else if (regForm) {
        await api.put(`/regulations/${regForm.id}`, payload);
        setNotice(`Đã cập nhật văn bản ${rDocNo}.`);
      }
      setRegForm(null);
      await loadDisclosure();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const deleteReg = async (r: RegulationDoc) => {
    if (!window.confirm(`Xác nhận xóa văn bản "${r.docNumber} — ${r.title}"?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/regulations/${r.id}`);
      setNotice(`Đã xóa văn bản ${r.docNumber}.`);
      await loadDisclosure();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleSubmitFeedback = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.post('/feedbacks', { subject: fbSubject, content: fbContent });
      setFbSubject('');
      setFbContent('');
      setNotice('Đã gửi ý kiến giám sát / phản ánh tới Phòng HT&CNTT (Điều 8.3.a & Điều 37.5).');
      await loadDisclosure();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleUpdateFeedback = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editFb) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/feedbacks/${editFb.id}`, { subject: editFbSubject, content: editFbContent });
      setEditFb(null);
      setNotice('Đã cập nhật kiến nghị giám sát.');
      await loadDisclosure();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteFeedback = async (f: FeedbackItem) => {
    if (!window.confirm(`Xác nhận xóa kiến nghị "${f.subject}"?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/feedbacks/${f.id}`);
      setNotice('Đã xóa kiến nghị.');
      await loadDisclosure();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleRespondFeedback = async (f: FeedbackItem) => {
    const ans = window.prompt('Nhập nội dung phản hồi:');
    if (!ans || !ans.trim()) return;
    setError(null);
    setNotice(null);
    try {
      await api.post(`/feedbacks/${f.id}/respond`, { responseNote: ans.trim() });
      setNotice('Đã gửi phản hồi kiến nghị giám sát.');
      await loadDisclosure();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const columns = data && data.rows.length > 0 ? Object.keys(data.rows[0]) : [];

  return (
    <div className="min-h-screen bg-slate-50">
      {!user && (
        <header className="bg-[#0B3D91] text-white px-6 py-4 flex items-center justify-between">
          <div className="flex items-center gap-3">
            <Landmark className="w-6 h-6" />
            <div>
              <div className="font-bold text-base">CỔNG CÔNG KHAI TÀI SẢN CÔNG — TRƯỜNG ĐẠI HỌC NHA TRANG</div>
              <div className="text-xs text-blue-200">Thực hiện Điều 8 & Điều 10 Quyết định số 686/QĐ-ĐHNT (11/05/2026)</div>
            </div>
          </div>
          <Link to="/login" className="px-3.5 py-1.5 bg-white text-[#0B3D91] text-xs font-bold rounded-lg">
            Đăng nhập nội bộ
          </Link>
        </header>
      )}

      <div className="max-w-7xl mx-auto p-4 lg:p-6 space-y-6">
        <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
          <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
            <div>
              <h1 className="text-xl font-bold text-slate-900 flex items-center gap-2">
                <Globe className="w-5 h-5 text-[#0B3D91]" />
                Công khai Tài sản công Hằng năm (Biểu mẫu 01–04/CKTS)
              </h1>
              <div className="text-xs text-emerald-700 font-medium mt-1 flex items-center gap-1">
                <ShieldCheck className="w-4 h-4" />
                Bảo mật BR-11: Đã lọc ẩn tuyệt đối tài sản thuộc bí mật nhà nước theo Điều 8.1 QĐ 686.
              </div>
            </div>

            <div className="flex flex-wrap items-center gap-2">
              <select
                aria-label="Chọn đơn vị hạch toán độc lập"
                value={unitId}
                onChange={(e) => setUnitId(e.target.value)}
                className="px-3 py-2 text-sm border rounded-lg bg-white"
              >
                <option value="">Toàn trường ĐH Nha Trang</option>
                {publicUnits.map((u) => (
                  <option key={u.id} value={u.id}>
                    {u.code} — {u.name}
                  </option>
                ))}
              </select>
              <select value={year} onChange={(e) => setYear(Number(e.target.value))} className="px-3 py-2 text-sm border rounded-lg bg-white">
                {YEAR_OPTIONS.map((y) => (
                  <option key={y} value={y}>Năm {y}</option>
                ))}
              </select>
              <button onClick={() => void handleExport('excel')} className="px-3 py-2 text-xs font-semibold bg-emerald-600 text-white rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <FileSpreadsheet className="w-4 h-4" /> Xuất Excel
              </button>
              <button onClick={() => void handleExport('pdf')} className="px-3 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <FileDown className="w-4 h-4" /> Xuất PDF Niêm yết
              </button>
            </div>
          </div>

          <div className="flex flex-wrap gap-2">
            {FORMS.map((f) => (
              <button
                key={f.code}
                onClick={() => setFormCode(f.code)}
                className={`px-3.5 py-2 text-xs font-semibold rounded-lg border cursor-pointer ${
                  formCode === f.code ? 'bg-[#0B3D91] text-white border-[#0B3D91]' : 'bg-white text-slate-700 border-slate-300 hover:bg-slate-50'
                }`}
              >
                {f.label}
              </button>
            ))}
          </div>

          {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
          {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

          {data && (
            <div className="space-y-3">
              <div className="flex flex-wrap items-center justify-between text-xs bg-blue-50/70 text-[#0B3D91] p-3 rounded-xl">
                <span><strong>{data.formCode}:</strong> {data.formTitle} — Phạm vi: <strong>{data.scopeTitle}</strong></span>
                <span>Số bản ghi: <strong>{data.totalRecords}</strong> · Tổng giá trị: <strong>{new Intl.NumberFormat('vi-VN').format(data.totalValue)} ₫</strong></span>
              </div>

              <div className="overflow-x-auto border border-slate-200 rounded-xl">
                <table className="w-full text-xs text-left">
                  <thead className="bg-slate-50 border-b text-slate-600 font-semibold">
                    <tr>
                      {columns.map((c) => <th key={c} className="px-3 py-2.5">{CKTS_COLUMN_LABELS[c] ?? c}</th>)}
                    </tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {data.rows.length === 0 ? (
                      <tr><td colSpan={Math.max(1, columns.length)} className="px-4 py-6 text-center text-slate-400">Chưa có dữ liệu công khai phát sinh cho biểu mẫu này.</td></tr>
                    ) : (
                      data.rows.map((row, idx) => (
                        <tr key={idx} className="hover:bg-slate-50">
                          {columns.map((c) => (
                            <td
                              key={c}
                              className={`px-3 py-2.5 ${
                                typeof row[c] === 'number'
                                  ? 'text-right font-mono whitespace-nowrap tabular-nums'
                                  : c.toLowerCase().includes('code') || c.toLowerCase().includes('status') || c.toLowerCase().includes('date')
                                    ? 'whitespace-nowrap tabular-nums'
                                    : ''
                              }`}
                            >
                              {typeof row[c] === 'number'
                                ? `${new Intl.NumberFormat('vi-VN').format(row[c] as number)} ₫`
                                : viEnum(row[c] != null ? String(row[c]) : null)}
                            </td>
                          ))}
                        </tr>
                      ))
                    )}
                  </tbody>
                </table>
              </div>
            </div>
          )}
        </div>

        {/* Thư viện Văn bản & Hộp thư Kiến nghị Giám sát */}
        <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
          <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <div className="flex items-center justify-between gap-2">
              <h2 className="text-base font-bold text-slate-900 flex items-center gap-2">
                <BookOpen className="w-4 h-4 text-[#0B3D91]" />
                Thư viện Văn bản Quy định ({regs.length})
              </h2>
              {canManageRegs && (
                <button onClick={() => openRegForm('CREATE')} className="px-2.5 py-1.5 bg-[#0B3D91] text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1 cursor-pointer">
                  <Plus className="w-3.5 h-3.5" /> Thêm văn bản
                </button>
              )}
            </div>
            <div className="space-y-2.5">
              {regs.map((r) => (
                <div key={r.id} className="p-3 rounded-xl border border-slate-200 bg-slate-50/50">
                  <div className="flex items-center justify-between text-xs">
                    <span className="font-mono font-bold text-[#0B3D91]">{r.docNumber}</span>
                    <div className="flex items-center gap-1">
                      <span className="text-slate-400 mr-1">Ban hành: {r.issuedDate}</span>
                      <button onClick={() => setDetailReg(r)} title="Xem chi tiết" className="p-1 text-slate-500 hover:text-[#0B3D91] rounded cursor-pointer"><Eye className="w-3.5 h-3.5" /></button>
                      {canManageRegs && (
                        <>
                          <button onClick={() => openRegForm(r)} title="Sửa văn bản" className="p-1 text-slate-500 hover:text-amber-700 rounded cursor-pointer"><Pencil className="w-3.5 h-3.5" /></button>
                          <button onClick={() => void deleteReg(r)} title="Xóa văn bản" className="p-1 text-slate-500 hover:text-rose-700 rounded cursor-pointer"><Trash2 className="w-3.5 h-3.5" /></button>
                        </>
                      )}
                    </div>
                  </div>
                  <div className="font-semibold text-sm text-slate-900 mt-0.5">{r.title}</div>
                  <div className="text-xs text-slate-500 mt-1">{r.summary}</div>
                </div>
              ))}
            </div>
          </div>

          <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <h2 className="text-base font-bold text-slate-900 flex items-center gap-2">
              <MessageSquarePlus className="w-4 h-4 text-teal-600" />
              Hộp thư Ý kiến Giám sát & Phản ánh ({feedbacks.length})
            </h2>
            {user ? (
              <>
                <form onSubmit={handleSubmitFeedback} className="space-y-2.5">
                  <input required value={fbSubject} onChange={(e) => setFbSubject(e.target.value)} placeholder="Tiêu đề kiến nghị / phản ánh vướng mắc..." className="w-full px-3 py-2 text-sm border rounded-lg" />
                  <textarea required rows={2} value={fbContent} onChange={(e) => setFbContent(e.target.value)} placeholder="Nội dung góp ý gửi Phòng HT&CNTT tổng hợp báo cáo Hiệu trưởng..." className="w-full px-3 py-2 text-sm border rounded-lg" />
                  <button type="submit" className="px-4 py-2 bg-teal-600 text-white text-xs font-semibold rounded-lg cursor-pointer">Gửi kiến nghị giám sát</button>
                </form>
                <div className="space-y-2 pt-2 border-t max-h-60 overflow-y-auto">
                  {feedbacks.map((f) => {
                    const isOwnerOrAdmin = f.submittedByCode === user.employeeCode || hasRole('INFRA_IT_ADMIN');
                    return (
                      <div key={f.id} className="p-2.5 rounded-lg border text-xs">
                        <div className="flex justify-between items-center gap-2 font-semibold">
                          <span>{f.subject}</span>
                          <div className="flex items-center gap-1">
                            <span className="text-teal-700 mr-1">{viEnum(f.status, FEEDBACK_STATUS_VI)}</span>
                            <button onClick={() => setDetailFb(f)} title="Xem chi tiết" className="p-1 text-slate-500 hover:text-[#0B3D91] rounded cursor-pointer"><Eye className="w-3.5 h-3.5" /></button>
                            {isOwnerOrAdmin && f.status !== 'RESPONDED' && (
                              <button onClick={() => { setEditFb(f); setEditFbSubject(f.subject); setEditFbContent(f.content); }} title="Sửa góp ý" className="p-1 text-slate-500 hover:text-amber-700 rounded cursor-pointer"><Pencil className="w-3.5 h-3.5" /></button>
                            )}
                            {isOwnerOrAdmin && (f.status !== 'RESPONDED' || hasRole('INFRA_IT_ADMIN')) && (
                              <button onClick={() => void handleDeleteFeedback(f)} title="Xóa góp ý" className="p-1 text-slate-500 hover:text-rose-700 rounded cursor-pointer"><Trash2 className="w-3.5 h-3.5" /></button>
                            )}
                          </div>
                        </div>
                        <div className="text-slate-500 mt-0.5">{f.submittedByName} ({f.submittedByCode}): {f.content}</div>
                        {f.responseNote && <div className="text-emerald-700 mt-1 font-medium">Phản hồi: {f.responseNote}</div>}
                        {hasRole('INFRA_IT_ADMIN', 'RECTOR') && f.status !== 'RESPONDED' && (
                          <button
                            onClick={() => void handleRespondFeedback(f)}
                            className="mt-1 text-[#0B3D91] font-semibold underline cursor-pointer"
                          >
                            Phản hồi
                          </button>
                        )}
                      </div>
                    );
                  })}
                </div>
              </>
            ) : (
              <div className="text-xs text-slate-500 p-4 rounded-xl bg-slate-50 border">
                Vui lòng <Link to="/login" className="text-[#0B3D91] font-semibold underline">đăng nhập bằng tài khoản VC, NLĐ</Link> để gửi kiến nghị giám sát trực tuyến.
              </div>
            )}
          </div>
        </div>
      </div>

      {/* MODALS */}
      {detailReg && (
        <Modal title={`Văn bản: ${detailReg.docNumber}`} subtitle={detailReg.title} onClose={() => setDetailReg(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Số hiệu:</span><div className="font-mono font-bold text-[#0B3D91] mt-0.5">{detailReg.docNumber}</div></div>
            <div><span className="text-slate-500">Phân loại:</span><div className="font-semibold mt-0.5">{detailReg.category}</div></div>
            <div><span className="text-slate-500">Ngày ban hành:</span><div className="mt-0.5">{detailReg.issuedDate}</div></div>
          </div>
          <div className="text-xs leading-relaxed text-slate-700">{detailReg.summary}</div>
        </Modal>
      )}

      {regForm && (
        <Modal title={regForm === 'CREATE' ? 'Thêm văn bản quy định mới' : `Sửa văn bản: ${regForm.docNumber}`} onClose={() => setRegForm(null)}>
          <form onSubmit={saveReg} className="space-y-3 text-sm">
            <div className="grid grid-cols-2 gap-3">
              <div><label className="block text-xs font-semibold mb-1">Số hiệu văn bản *</label><input required value={rDocNo} onChange={(e) => setRDocNo(e.target.value)} placeholder="VD: 686/QĐ-ĐHNT" className="w-full px-3 py-2 border rounded-lg" /></div>
              <div><label className="block text-xs font-semibold mb-1">Ngày ban hành *</label><input type="date" required value={rDate} onChange={(e) => setRDate(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            </div>
            <div><label className="block text-xs font-semibold mb-1">Tiêu đề văn bản *</label><input required value={rTitle} onChange={(e) => setRTitle(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div><label className="block text-xs font-semibold mb-1">Phân loại</label><input required value={rCategory} onChange={(e) => setRCategory(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div><label className="block text-xs font-semibold mb-1">Tóm tắt nội dung *</label><textarea required rows={3} value={rSummary} onChange={(e) => setRSummary(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setRegForm(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu văn bản</button>
            </div>
          </form>
        </Modal>
      )}

      {detailFb && (
        <Modal title="Chi tiết kiến nghị giám sát" subtitle={detailFb.subject} onClose={() => setDetailFb(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Người gửi:</span><div className="font-semibold mt-0.5">{detailFb.submittedByName} ({detailFb.submittedByCode})</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="font-semibold text-teal-700 mt-0.5">{viEnum(detailFb.status, FEEDBACK_STATUS_VI)}</div></div>
            <div><span className="text-slate-500">Thời gian gửi:</span><div className="mt-0.5">{new Date(detailFb.createdAt).toLocaleString('vi-VN')}</div></div>
            <div><span className="text-slate-500">Thời gian phản hồi:</span><div className="mt-0.5">{detailFb.respondedAt ? new Date(detailFb.respondedAt).toLocaleString('vi-VN') : 'Chưa phản hồi'}</div></div>
          </div>
          <div className="text-xs space-y-2">
            <div><strong>Nội dung kiến nghị:</strong> {detailFb.content}</div>
            {detailFb.responseNote && <div className="p-3 rounded-lg bg-emerald-50 text-emerald-800"><strong>Phản hồi của Nhà trường:</strong> {detailFb.responseNote}</div>}
          </div>
        </Modal>
      )}

      {editFb && (
        <Modal title="Chỉnh sửa kiến nghị giám sát" onClose={() => setEditFb(null)}>
          <form onSubmit={handleUpdateFeedback} className="space-y-3 text-sm">
            <div><label className="block text-xs font-semibold mb-1">Tiêu đề *</label><input required value={editFbSubject} onChange={(e) => setEditFbSubject(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div><label className="block text-xs font-semibold mb-1">Nội dung *</label><textarea required rows={3} value={editFbContent} onChange={(e) => setEditFbContent(e.target.value)} className="w-full px-3 py-2 border rounded-lg" /></div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setEditFb(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
