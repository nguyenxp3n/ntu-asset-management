import React, { useEffect, useState } from 'react';
import { CheckCircle2, ClipboardList, Eye, Pencil, Plus, ShieldCheck, Trash2 } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { BUDGET_SOURCE_VI, DISPOSAL_METHOD_VI, WORKFLOW_STATUS_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { Modal } from '../components/DetailModal';
import type { AssetCategory, AssetItem, DisposalRequestItem, OrganizationUnit, ProcurementPlanItem } from '../types/api';

const fmtVnd = (n: number) => `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;

export function DisposalsPage() {
  const { user, hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const isFinance = hasRole('FINANCE_STAFF');
  const isRector = hasRole('RECTOR');
  const canFinanceOrAdmin = hasRole('INFRA_IT_ADMIN', 'FINANCE_STAFF', 'RECTOR');
  const canEdit = hasRole('INFRA_IT_ADMIN', 'UNIT_MANAGER', 'FINANCE_STAFF', 'RECTOR');
  const hasDelegation = (scope: string) =>
    Boolean(user?.activeDelegations?.some((d) => d.scope === scope || d.scope === 'ALL'));
  const canApproveDisposal = isRector || hasDelegation('DISPOSAL');
  const canAdvancePlan = (status: string) => {
    if (status === 'APPROVED' || status === 'REJECTED' || status === 'COMPLETED' || status === 'CANCELLED') {
      return false;
    }
    if (isAdmin && status === 'PENDING_REVIEW') return true;
    if (isFinance && (status === 'PENDING_FINANCE_REVIEW' || status === 'PENDING_APPROVAL')) return true;
    if ((isRector || hasDelegation('PROCUREMENT')) && (status === 'PENDING_RECTOR_APPROVAL' || status === 'PENDING_APPROVAL')) return true;
    return false;
  };
  const [tab, setTab] = useState<'disposals' | 'plans'>('disposals');

  const [disposals, setDisposals] = useState<DisposalRequestItem[]>([]);
  const [plans, setPlans] = useState<ProcurementPlanItem[]>([]);
  const [assets, setAssets] = useState<AssetItem[]>([]);
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [categories, setCategories] = useState<AssetCategory[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Disposal create
  const [assetId, setAssetId] = useState('');
  const [method, setMethod] = useState('DEMOLISH_DESTROY');
  const [reason, setReason] = useState('');

  // Disposal detail, edit & settlement complete modal
  const [detailDisp, setDetailDisp] = useState<DisposalRequestItem | null>(null);
  const [editDisp, setEditDisp] = useState<DisposalRequestItem | null>(null);
  const [editDispMethod, setEditDispMethod] = useState('DEMOLISH_DESTROY');
  const [editDispReason, setEditDispReason] = useState('');
  const [completeDisp, setCompleteDisp] = useState<DisposalRequestItem | null>(null);
  const [proceedsAmount, setProceedsAmount] = useState('0');
  const [expenseAmount, setExpenseAmount] = useState('0');
  const [createSalvagedAsset, setCreateSalvagedAsset] = useState(false);
  const [salvagedAssetCode, setSalvagedAssetCode] = useState('');
  const [salvagedAssetName, setSalvagedAssetName] = useState('');
  const [salvagedEstimatedValue, setSalvagedEstimatedValue] = useState('0');

  // Plan create (WF-01)
  const [planYear, setPlanYear] = useState('2027');
  const [planUnitId, setPlanUnitId] = useState('');
  const [planBudget, setPlanBudget] = useState('STATE_BUDGET');
  const [planTitle, setPlanTitle] = useState('');
  const [planCatId, setPlanCatId] = useState('');
  const [planQty, setPlanQty] = useState('5');
  const [planPrice, setPlanPrice] = useState('22000000');

  // Plan detail & edit
  const [detailPlan, setDetailPlan] = useState<ProcurementPlanItem | null>(null);
  const [editPlan, setEditPlan] = useState<ProcurementPlanItem | null>(null);
  const [editPlanYear, setEditPlanYear] = useState('2027');
  const [editPlanBudget, setEditPlanBudget] = useState('STATE_BUDGET');
  const [editPlanTitle, setEditPlanTitle] = useState('');
  const [editPlanQty, setEditPlanQty] = useState('1');
  const [editPlanPrice, setEditPlanPrice] = useState('10000000');
  const [editPlanCatId, setEditPlanCatId] = useState('');

  const loadData = async () => {
    try {
      const [dRes, pRes, aRes, uRes, cRes] = await Promise.all([
        api.get<DisposalRequestItem[]>('/disposals'),
        api.get<ProcurementPlanItem[]>('/procurement-plans'),
        api.get<AssetItem[]>('/assets'),
        api.get<OrganizationUnit[]>('/org-units'),
        api.get<AssetCategory[]>('/categories'),
      ]);
      setDisposals(dRes.data);
      setPlans(pRes.data);
      const eligible = aRes.data.filter((a) => !['LIQUIDATED', 'DESTROYED', 'WRITTEN_OFF'].includes(a.status));
      setAssets(eligible);
      setUnits(uRes.data);
      setCategories(cRes.data);
      if (!assetId && eligible.length > 0) setAssetId(eligible[0].id);
      if (!planUnitId && uRes.data.length > 0) setPlanUnitId(uRes.data.find((u) => u.code === 'K_CNTT')?.id ?? uRes.data[0].id);
      if (!planCatId && cRes.data.length > 0) setPlanCatId(cRes.data[0].id);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<DisposalRequestItem[]>('/disposals'),
      api.get<ProcurementPlanItem[]>('/procurement-plans'),
      api.get<AssetItem[]>('/assets'),
      api.get<OrganizationUnit[]>('/org-units'),
      api.get<AssetCategory[]>('/categories'),
    ])
      .then(([dRes, pRes, aRes, uRes, cRes]) => {
        if (!active) return;
        setDisposals(dRes.data);
        setPlans(pRes.data);
        const eligible = aRes.data.filter((a) => !['LIQUIDATED', 'DESTROYED', 'WRITTEN_OFF'].includes(a.status));
        setAssets(eligible);
        setUnits(uRes.data);
        setCategories(cRes.data);
        if (eligible.length > 0) setAssetId(eligible[0].id);
        if (uRes.data.length > 0) setPlanUnitId(uRes.data.find((u) => u.code === 'K_CNTT')?.id ?? uRes.data[0].id);
        if (cRes.data.length > 0) setPlanCatId(cRes.data[0].id);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, []);

  const handleCreateDisposal = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post<DisposalRequestItem>('/disposals', {
        assetId,
        method,
        destroyTechnique: method === 'DESTROY_CONFIDENTIAL' ? 'MECHANICAL' : 'NONE',
        reason,
      });
      setReason('');
      setNotice(
        data.requiresMoetApproval
          ? 'BR-06 kích hoạt: Tài sản nguyên giá >= 500 triệu -> Chuyển trạng thái Trình Bộ trưởng Bộ GD&ĐT!'
          : `Đã tạo hồ sơ ${data.requestNo} thuộc thẩm quyền phê duyệt của Hiệu trưởng (< 500 triệu).`
      );
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditDisposal = (d: DisposalRequestItem) => {
    setEditDisp(d);
    setEditDispMethod(d.method);
    setEditDispReason(d.reason);
  };

  const handleUpdateDisposal = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editDisp) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/disposals/${editDisp.id}`, {
        method: editDispMethod,
        destroyTechnique: editDispMethod === 'DESTROY_CONFIDENTIAL' ? 'MECHANICAL' : 'NONE',
        reason: editDispReason,
      });
      setEditDisp(null);
      setNotice(`Đã cập nhật hồ sơ thanh lý ${editDisp.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteDisposal = async (d: DisposalRequestItem) => {
    if (!window.confirm(`Xác nhận hủy/xóa hồ sơ thanh lý ${d.requestNo}? Trạng thái tài sản sẽ được khôi phục về Đang sử dụng.`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/disposals/${d.id}`);
      setNotice(`Đã xóa hồ sơ thanh lý ${d.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleApproveDisposal = async (d: DisposalRequestItem) => {
    const promptMsg = d.requiresMoetApproval
      ? 'BẮT BUỘC nhập Số Quyết định phê duyệt của Bộ trưởng Bộ GD&ĐT (Điều 28.3.a):'
      : 'Nhập Số Quyết định phê duyệt của Hiệu trưởng (tùy chọn):';
    const refNo = window.prompt(promptMsg, d.requiresMoetApproval ? 'QD-BGD-2026-01' : `QD-TL-${d.requestNo}`);
    if (refNo === null) return;
    setError(null);
    try {
      await api.post(`/disposals/${d.id}/approve`, { decisionRefNo: refNo });
      setNotice(`Đã phê duyệt hồ sơ ${d.requestNo}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openCompleteDisposal = (d: DisposalRequestItem) => {
    setCompleteDisp(d);
    setProceedsAmount('0');
    setExpenseAmount('0');
    setCreateSalvagedAsset(false);
    setSalvagedAssetCode(`TH-${d.assetCode}`);
    setSalvagedAssetName(`Vật tư thu hồi từ ${d.assetName}`);
    setSalvagedEstimatedValue('0');
  };

  const handleCompleteDisposal = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!completeDisp) return;
    setError(null);
    setNotice(null);
    const salvageChecked = completeDisp.method === 'DEMOLISH_DESTROY' && createSalvagedAsset;
    try {
      await api.post(`/disposals/${completeDisp.id}/complete`, {
        proceedsAmount: Math.max(0, Number(proceedsAmount) || 0),
        expenseAmount: Math.max(0, Number(expenseAmount) || 0),
        createSalvagedAsset: salvageChecked,
        salvagedAssetCode: salvageChecked ? salvagedAssetCode.trim() || null : null,
        salvagedAssetName: salvageChecked ? salvagedAssetName.trim() || null : null,
        salvagedEstimatedValue: salvageChecked ? Math.max(0, Number(salvagedEstimatedValue) || 0) : null,
      });
      setNotice(`Đã hoàn tất xử lý hồ sơ ${completeDisp.requestNo} (đã quyết toán thu/chi bù Điều 31).`);
      setCompleteDisp(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCreatePlan = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.post('/procurement-plans', {
        fiscalYear: Number(planYear),
        unitId: planUnitId,
        budgetSource: planBudget,
        title: planTitle,
        lineItems: [{ categoryId: planCatId, itemName: planTitle, quantity: Number(planQty), estimatedUnitPrice: Number(planPrice) }],
      });
      setPlanTitle('');
      setNotice('Đã tạo Kế hoạch mua sắm/bảo trì năm gửi Phòng HT&CNTT thẩm định (WF-01).');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditPlan = (p: ProcurementPlanItem) => {
    setEditPlan(p);
    setEditPlanYear(String(p.fiscalYear));
    setEditPlanBudget(p.budgetSource);
    setEditPlanTitle(p.title);
    try {
      const items = JSON.parse(p.lineItemsJson) as { CategoryId?: string; categoryId?: string; Quantity?: number; quantity?: number; EstimatedUnitPrice?: number; estimatedUnitPrice?: number }[];
      const first = items[0];
      setEditPlanCatId(first?.CategoryId ?? first?.categoryId ?? categories[0]?.id ?? '');
      setEditPlanQty(String(first?.Quantity ?? first?.quantity ?? 1));
      setEditPlanPrice(String(first?.EstimatedUnitPrice ?? first?.estimatedUnitPrice ?? p.totalEstimatedCost));
    } catch {
      setEditPlanCatId(categories[0]?.id ?? '');
      setEditPlanQty('1');
      setEditPlanPrice(String(p.totalEstimatedCost));
    }
  };

  const handleUpdatePlan = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editPlan) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/procurement-plans/${editPlan.id}`, {
        fiscalYear: Number(editPlanYear),
        budgetSource: editPlanBudget,
        title: editPlanTitle,
        quotaJustification: editPlan.quotaJustification ?? null,
        lineItems: [{ categoryId: editPlanCatId, itemName: editPlanTitle, quantity: Number(editPlanQty), estimatedUnitPrice: Number(editPlanPrice) }],
      });
      setEditPlan(null);
      setNotice(`Đã cập nhật kế hoạch ${editPlan.planCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeletePlan = async (p: ProcurementPlanItem) => {
    if (!window.confirm(`Xác nhận xóa kế hoạch mua sắm ${p.planCode} (${p.title})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/procurement-plans/${p.id}`);
      setNotice(`Đã xóa kế hoạch ${p.planCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleAdvancePlan = async (id: string) => {
    setError(null);
    try {
      await api.post(`/procurement-plans/${id}/advance?decision=APPROVE`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-xl font-bold text-slate-900">Thanh lý, Tiêu hủy & Kế hoạch Mua sắm năm</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            WF-06 (Phân cấp 500 triệu Bộ GD&ĐT vs Hiệu trưởng — BR-06, Vật tư thu hồi BR-08) · WF-01 (Kế hoạch mua sắm năm).
          </p>
        </div>
        <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
          <button onClick={() => setTab('disposals')} className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'disposals' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Trash2 className="w-4 h-4 shrink-0" /> Thanh lý / Tiêu hủy ({disposals.length})
          </button>
          <button onClick={() => setTab('plans')} className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'plans' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <ClipboardList className="w-4 h-4 shrink-0" /> Kế hoạch Mua sắm ({plans.length})
          </button>
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {tab === 'disposals' ? (
        <div className="space-y-5">
          {canEdit && (
            <form onSubmit={handleCreateDisposal} className="bg-white rounded-xl border border-slate-200 p-5 grid grid-cols-1 md:grid-cols-4 gap-3 items-end">
              <div className="md:col-span-2">
                <label className="block text-xs font-semibold text-slate-600 mb-1">Chọn tài sản đề xuất xử lý</label>
                <select value={assetId} onChange={(e) => setAssetId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                  {assets.map((a) => (
                    <option key={a.id} value={a.id}>{a.assetCode} — {a.name} ({fmtVnd(a.originalCost)})</option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Hình thức (Điều 27–29)</label>
                <select value={method} onChange={(e) => setMethod(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                  <option value="DEMOLISH_DESTROY">Thanh lý Phá dỡ / Hủy bỏ (BR-08)</option>
                  <option value="SALE_AUCTION">Bán đấu giá</option>
                  <option value="SALE_DIRECT">Bán trực tiếp giá trị nhỏ</option>
                  <option value="DESTROY_CONFIDENTIAL">Tiêu hủy (Bí mật NN / Môi trường)</option>
                </select>
              </div>
              <button type="submit" className="px-4 py-2 bg-rose-700 hover:bg-rose-800 text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-1.5 cursor-pointer">
                <Plus className="w-4 h-4" /> Đề xuất xử lý
              </button>
              <input required value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Lý do thanh lý / tiêu hủy (VD: Hết khấu hao, hư hỏng không sửa được)..." className="px-3 py-2 text-sm border rounded-lg md:col-span-4" />
            </form>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Số hồ sơ</th>
                  <th className="px-4 py-3">Tài sản & Nguyên giá</th>
                  <th className="px-4 py-3">Thẩm quyền (BR-06)</th>
                  <th className="px-4 py-3">Trạng thái / Quyết toán</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {disposals.length === 0 ? (
                  <tr><td colSpan={5} className="px-4 py-8 text-center text-slate-400">Chưa có hồ sơ thanh lý/tiêu hủy nào.</td></tr>
                ) : (
                  disposals.map((d) => (
                    <tr key={d.id} className="hover:bg-slate-50/70 transition-colors">
                      <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{d.requestNo}</td>
                      <td className="px-4 py-3 min-w-[230px]">
                        <div className="font-medium text-slate-900">{d.assetCode} — {d.assetName}</div>
                        <div className="text-xs text-slate-500 mt-0.5 tabular-nums">{fmtVnd(d.assetOriginalCost)} · {viEnum(d.method, DISPOSAL_METHOD_VI)}</div>
                      </td>
                      <td className="px-4 py-3 whitespace-nowrap">
                        {d.requiresMoetApproval ? (
                          <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-bold bg-purple-100 text-purple-800 border border-purple-200 rounded-full">Bộ trưởng Bộ GD&ĐT (&ge; 500tr)</span>
                        ) : (
                          <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-blue-50 text-blue-700 border border-blue-200 rounded-full">Hiệu trưởng (&lt; 500tr)</span>
                        )}
                      </td>
                      <td className="px-4 py-3 text-xs whitespace-nowrap">
                        <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-slate-100 text-slate-700 border border-slate-200 rounded-full">{viEnum(d.status, WORKFLOW_STATUS_VI)}</span>
                        {d.status === 'COMPLETED' && (
                          <div className="text-slate-500 mt-1 tabular-nums">
                            Thu: {fmtVnd(d.proceedsAmount)} · Chi: {fmtVnd(d.expenseAmount)}
                            {d.netSupplementAmount > 0 && ` · Bù chi: ${fmtVnd(d.netSupplementAmount)}`}
                          </div>
                        )}
                      </td>
                      <td className="px-4 py-3 text-right whitespace-nowrap">
                        <div className="inline-flex items-center gap-1">
                          <button onClick={() => setDetailDisp(d)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                            <Eye className="w-4 h-4" />
                          </button>
                          {(d.status === 'PENDING_APPROVAL' || d.status === 'PENDING_MOET_APPROVAL') && canEdit && (
                            <>
                              <button onClick={() => openEditDisposal(d)} title="Sửa hồ sơ" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer">
                                <Pencil className="w-4 h-4" />
                              </button>
                              <button onClick={() => void handleDeleteDisposal(d)} title="Hủy/Xóa hồ sơ" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer">
                                <Trash2 className="w-4 h-4" />
                              </button>
                            </>
                          )}
                          {(d.status === 'PENDING_APPROVAL' || d.status === 'PENDING_MOET_APPROVAL') && canApproveDisposal && (
                            <button onClick={() => void handleApproveDisposal(d)} className="px-2.5 py-1 text-xs font-semibold bg-purple-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer">
                              <ShieldCheck className="w-3.5 h-3.5" /> Phê duyệt
                            </button>
                          )}
                          {d.status === 'APPROVED' && canFinanceOrAdmin && (
                            <button onClick={() => openCompleteDisposal(d)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg inline-flex items-center gap-1 cursor-pointer">
                              <CheckCircle2 className="w-3.5 h-3.5" /> Hoàn tất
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
        <div className="space-y-5">
          {canEdit && (
            <form onSubmit={handleCreatePlan} className="bg-white rounded-xl border border-slate-200 p-5 grid grid-cols-1 md:grid-cols-6 gap-3 items-end">
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Năm KH</label>
                <input type="number" min={2020} value={planYear} onChange={(e) => setPlanYear(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
              </div>
              <div className="md:col-span-2">
                <label className="block text-xs font-semibold text-slate-600 mb-1">Đơn vị đề xuất</label>
                <select value={planUnitId} onChange={(e) => setPlanUnitId(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                  {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
                </select>
              </div>
              <div className="md:col-span-2">
                <label className="block text-xs font-semibold text-slate-600 mb-1">Nguồn kinh phí (Điều 11.1.c)</label>
                <select value={planBudget} onChange={(e) => setPlanBudget(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg bg-white">
                  {Object.entries(BUDGET_SOURCE_VI).map(([k, v]) => (
                    <option key={k} value={k}>{v}</option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Số lượng</label>
                <input type="number" min={1} required value={planQty} onChange={(e) => setPlanQty(e.target.value)} className="w-full px-3 py-2 text-sm border rounded-lg" />
              </div>
              <input required value={planTitle} onChange={(e) => setPlanTitle(e.target.value)} placeholder="Tên kế hoạch mua sắm/bảo trì (VD: Trang bị 05 PC Lab AI)..." className="px-3 py-2 text-sm border rounded-lg md:col-span-3" />
              <select value={planCatId} onChange={(e) => setPlanCatId(e.target.value)} className="px-3 py-2 text-sm border rounded-lg bg-white">
                {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
              </select>
              <input type="number" min={0} required value={planPrice} onChange={(e) => setPlanPrice(e.target.value)} placeholder="Đơn giá dự toán" className="px-3 py-2 text-sm border rounded-lg" />
              <button type="submit" className="px-4 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg cursor-pointer">Lập kế hoạch</button>
            </form>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã KH</th>
                  <th className="px-4 py-3">Đơn vị & Nội dung</th>
                  <th className="px-4 py-3 text-right">Tổng dự toán</th>
                  <th className="px-4 py-3">Trạng thái</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {plans.map((p) => (
                  <tr key={p.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{p.planCode}</td>
                    <td className="px-4 py-3 min-w-[240px]">
                      <div className="font-medium text-slate-900">{p.title}</div>
                      <div className="text-xs text-slate-500 mt-0.5">{p.unitName} · {viEnum(p.budgetSource, BUDGET_SOURCE_VI)} {p.exceedsQuotaWarning ? '· ⚠ Vượt định mức (BR-04)' : ''}</div>
                    </td>
                    <td className="px-4 py-3 text-right font-mono font-semibold whitespace-nowrap tabular-nums">{fmtVnd(p.totalEstimatedCost)}</td>
                    <td className="px-4 py-3 whitespace-nowrap"><span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-blue-50 text-[#0B3D91] border border-blue-200 rounded-full">{viEnum(p.status, WORKFLOW_STATUS_VI)}</span></td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setDetailPlan(p)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                          <Eye className="w-4 h-4" />
                        </button>
                        {(p.status === 'DRAFT' || p.status === 'PENDING_REVIEW') && canEdit && (
                          <>
                            <button onClick={() => openEditPlan(p)} title="Sửa kế hoạch" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer">
                              <Pencil className="w-4 h-4" />
                            </button>
                            <button onClick={() => void handleDeletePlan(p)} title="Xóa kế hoạch" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer">
                              <Trash2 className="w-4 h-4" />
                            </button>
                          </>
                        )}
                        {canAdvancePlan(p.status) && (
                          <button onClick={() => void handleAdvancePlan(p.id)} className="px-2.5 py-1 text-xs font-semibold bg-emerald-600 text-white rounded-lg cursor-pointer">
                            Thẩm định / Duyệt
                          </button>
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

      {detailDisp && (
        <Modal title={`Chi tiết hồ sơ thanh lý: ${detailDisp.requestNo}`} subtitle={`${detailDisp.assetCode} — ${detailDisp.assetName}`} onClose={() => setDetailDisp(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Hình thức xử lý:</span><div className="font-semibold mt-0.5">{viEnum(detailDisp.method, DISPOSAL_METHOD_VI)}</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="font-semibold text-[#0B3D91] mt-0.5">{viEnum(detailDisp.status, WORKFLOW_STATUS_VI)}</div></div>
            <div><span className="text-slate-500">Nguyên giá TS:</span><div className="font-mono font-bold mt-0.5">{fmtVnd(detailDisp.assetOriginalCost)}</div></div>
            <div><span className="text-slate-500">Thẩm quyền (BR-06):</span><div className="font-semibold mt-0.5">{detailDisp.requiresMoetApproval ? 'Bộ trưởng Bộ GD&ĐT' : 'Hiệu trưởng ĐHNT'}</div></div>
            <div><span className="text-slate-500">Số quyết định:</span><div className="font-mono mt-0.5">{detailDisp.decisionRefNo ?? '—'}</div></div>
            <div><span className="text-slate-500">Người đề xuất:</span><div className="mt-0.5">{detailDisp.requestedByName}</div></div>
            <div><span className="text-slate-500">Tiền thu / Chi phí:</span><div className="font-mono mt-0.5">{fmtVnd(detailDisp.proceedsAmount)} / {fmtVnd(detailDisp.expenseAmount)}</div></div>
            <div><span className="text-slate-500">Kinh phí bù chi:</span><div className="font-mono text-rose-700 mt-0.5">{fmtVnd(detailDisp.netSupplementAmount)}</div></div>
          </div>
          <div className="text-xs"><span className="font-bold text-slate-700">Lý do:</span> {detailDisp.reason}</div>
        </Modal>
      )}

      {editDisp && (
        <Modal title={`Chỉnh sửa hồ sơ thanh lý: ${editDisp.requestNo}`} onClose={() => setEditDisp(null)}>
          <form onSubmit={handleUpdateDisposal} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Hình thức xử lý</label>
              <select value={editDispMethod} onChange={(e) => setEditDispMethod(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                <option value="DEMOLISH_DESTROY">Thanh lý Phá dỡ / Hủy bỏ (BR-08)</option>
                <option value="SALE_AUCTION">Bán đấu giá</option>
                <option value="SALE_DIRECT">Bán trực tiếp giá trị nhỏ</option>
                <option value="DESTROY_CONFIDENTIAL">Tiêu hủy (Bí mật NN / Môi trường)</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Lý do thanh lý *</label>
              <textarea required rows={3} value={editDispReason} onChange={(e) => setEditDispReason(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditDisp(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {detailPlan && (
        <Modal title={`Chi tiết Kế hoạch mua sắm: ${detailPlan.planCode}`} subtitle={detailPlan.title} onClose={() => setDetailPlan(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Năm kế hoạch:</span><div className="font-bold mt-0.5">{detailPlan.fiscalYear}</div></div>
            <div><span className="text-slate-500">Đơn vị đề xuất:</span><div className="font-semibold mt-0.5">{detailPlan.unitName}</div></div>
            <div><span className="text-slate-500">Nguồn kinh phí:</span><div className="font-semibold mt-0.5">{viEnum(detailPlan.budgetSource, BUDGET_SOURCE_VI)}</div></div>
            <div><span className="text-slate-500">Tổng dự toán:</span><div className="font-mono font-bold text-[#0B3D91] mt-0.5">{fmtVnd(detailPlan.totalEstimatedCost)}</div></div>
            <div><span className="text-slate-500">Trạng thái:</span><div className="font-semibold mt-0.5">{viEnum(detailPlan.status, WORKFLOW_STATUS_VI)}</div></div>
            <div><span className="text-slate-500">Người lập:</span><div className="mt-0.5">{detailPlan.createdByName}</div></div>
          </div>
          <div>
            <div className="text-xs font-bold text-slate-700 mb-1">Chi tiết hạng mục đề xuất</div>
            <pre className="p-3 bg-slate-900 text-slate-100 rounded-lg text-[11px] overflow-x-auto">{detailPlan.lineItemsJson}</pre>
          </div>
        </Modal>
      )}

      {editPlan && (
        <Modal title={`Chỉnh sửa Kế hoạch: ${editPlan.planCode}`} onClose={() => setEditPlan(null)}>
          <form onSubmit={handleUpdatePlan} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên kế hoạch *</label>
              <input required value={editPlanTitle} onChange={(e) => setEditPlanTitle(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Năm KH</label>
                <input type="number" required value={editPlanYear} onChange={(e) => setEditPlanYear(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Nguồn kinh phí</label>
                <select value={editPlanBudget} onChange={(e) => setEditPlanBudget(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                  {Object.entries(BUDGET_SOURCE_VI).map(([k, v]) => (
                    <option key={k} value={k}>{v}</option>
                  ))}
                </select>
              </div>
            </div>
            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Danh mục</label>
                <select value={editPlanCatId} onChange={(e) => setEditPlanCatId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                  {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Số lượng</label>
                <input type="number" min={1} required value={editPlanQty} onChange={(e) => setEditPlanQty(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn giá dự toán</label>
                <input type="number" min={0} required value={editPlanPrice} onChange={(e) => setEditPlanPrice(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditPlan(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {completeDisp && (
        <Modal
          title={`Quyết toán hoàn tất hồ sơ: ${completeDisp.requestNo}`}
          subtitle={`${completeDisp.assetCode} — ${completeDisp.assetName}`}
          onClose={() => setCompleteDisp(null)}
        >
          <form onSubmit={handleCompleteDisposal} className="space-y-3 text-sm">
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Tiền thu xử lý / thanh lý (VNĐ) *</label>
                <input
                  type="number"
                  min={0}
                  required
                  value={proceedsAmount}
                  onChange={(e) => setProceedsAmount(e.target.value)}
                  className="w-full px-3 py-2 border border-slate-300 rounded-lg"
                />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Chi phí xử lý (VNĐ) *</label>
                <input
                  type="number"
                  min={0}
                  required
                  value={expenseAmount}
                  onChange={(e) => setExpenseAmount(e.target.value)}
                  className="w-full px-3 py-2 border border-slate-300 rounded-lg"
                />
              </div>
            </div>
            {completeDisp.method === 'DEMOLISH_DESTROY' && (
              <div className="p-3 rounded-lg bg-slate-50 border border-slate-200 space-y-2.5">
                <label className="flex items-center gap-2 text-xs font-semibold text-slate-700 cursor-pointer">
                  <input
                    type="checkbox"
                    checked={createSalvagedAsset}
                    onChange={(e) => setCreateSalvagedAsset(e.target.checked)}
                  />
                  Thu hồi vật tư còn dùng được nhập lại kho (BR-08)
                </label>
                {createSalvagedAsset && (
                  <div className="grid grid-cols-1 sm:grid-cols-3 gap-2.5 pt-1">
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-600 mb-1">Mã tài sản thu hồi *</label>
                      <input
                        required
                        value={salvagedAssetCode}
                        onChange={(e) => setSalvagedAssetCode(e.target.value)}
                        className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg font-mono"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-600 mb-1">Tên vật tư thu hồi *</label>
                      <input
                        required
                        value={salvagedAssetName}
                        onChange={(e) => setSalvagedAssetName(e.target.value)}
                        className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg"
                      />
                    </div>
                    <div>
                      <label className="block text-[11px] font-semibold text-slate-600 mb-1">Giá trị ước tính (VNĐ) *</label>
                      <input
                        type="number"
                        min={0}
                        required
                        value={salvagedEstimatedValue}
                        onChange={(e) => setSalvagedEstimatedValue(e.target.value)}
                        className="w-full px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg"
                      />
                    </div>
                  </div>
                )}
              </div>
            )}
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setCompleteDisp(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-emerald-600 hover:bg-emerald-700 rounded-lg cursor-pointer">Xác nhận hoàn tất</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
