import React, { useEffect, useState } from 'react';
import { Ban, Eye, Pencil, Plus, UserCheck } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { DELEGATION_SCOPE_VI, viEnum } from '../lib/viLabels';
import { Modal } from '../components/DetailModal';
import type { AdminUser, DelegationItem } from '../types/api';

const SCOPES = [
  { value: 'ALL', label: 'Toàn bộ mảng QL&SD Tài sản công' },
  { value: 'TRANSFER', label: 'Điều chuyển tài sản liên đơn vị' },
  { value: 'DISPOSAL', label: 'Thanh lý / Bán / Tiêu hủy (< 500 triệu)' },
  { value: 'PROCUREMENT', label: 'Kế hoạch mua sắm / bảo trì năm' },
  { value: 'AUDIT_ADJUSTMENT', label: 'Ghi tăng / giảm sau kiểm kê' },
];

export function AdminDelegationsPage() {
  const [items, setItems] = useState<DelegationItem[]>([]);
  const [users, setUsers] = useState<AdminUser[]>([]);
  const [delegatorId, setDelegatorId] = useState('');
  const [delegateId, setDelegateId] = useState('');
  const [scope, setScope] = useState('ALL');
  const [decisionRefNo, setDecisionRefNo] = useState('');
  const [validFrom, setValidFrom] = useState(() => new Date().toISOString().slice(0, 10));
  const [validTo, setValidTo] = useState(() => new Date(Date.now() + 90 * 86400000).toISOString().slice(0, 10));
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Detail & Edit modal
  const [detailItem, setDetailItem] = useState<DelegationItem | null>(null);
  const [editItem, setEditItem] = useState<DelegationItem | null>(null);
  const [editScope, setEditScope] = useState('ALL');
  const [editRefNo, setEditRefNo] = useState('');
  const [editFrom, setEditFrom] = useState('');
  const [editTo, setEditTo] = useState('');

  const fetchDelegations = async () => {
    const [delRes, uRes] = await Promise.all([
      api.get<DelegationItem[]>('/admin/delegations'),
      api.get<AdminUser[]>('/admin/delegations/candidates'),
    ]);
    return { items: delRes.data, users: uRes.data };
  };

  const applyDelegationData = (delItems: DelegationItem[], candidateUsers: AdminUser[]) => {
    setItems(delItems);
    setUsers(candidateUsers);
    const rector = candidateUsers.find((u) => u.roles.some((r) => r.roleCode === 'RECTOR'));
    const vice = candidateUsers.find((u) => u.employeeCode === 'PHT001') ?? candidateUsers.find((u) => u.id !== rector?.id);
    if (rector) setDelegatorId((prev) => prev || rector.id);
    if (vice) setDelegateId((prev) => prev || vice.id);
  };

  const loadData = async () => {
    try {
      const data = await fetchDelegations();
      applyDelegationData(data.items, data.users);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    fetchDelegations()
      .then((data) => {
        if (!active) return;
        applyDelegationData(data.items, data.users);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, []);

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.post('/admin/delegations', {
        delegatorId,
        delegateId,
        scope,
        decisionRefNo: decisionRefNo.trim() || null,
        validFrom: new Date(validFrom).toISOString(),
        validTo: new Date(`${validTo}T23:59:59Z`).toISOString(),
      });
      setDecisionRefNo('');
      setNotice('Đã tạo bản ghi ủy quyền thành công.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openDetail = async (id: string) => {
    try {
      const { data } = await api.get<DelegationItem>(`/admin/delegations/${id}`);
      setDetailItem(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEdit = (d: DelegationItem) => {
    setEditItem(d);
    setEditScope(d.scope);
    setEditRefNo(d.decisionRefNo ?? '');
    setEditFrom(d.validFrom.slice(0, 10));
    setEditTo(d.validTo.slice(0, 10));
  };

  const handleUpdate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editItem) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/admin/delegations/${editItem.id}`, {
        scope: editScope,
        decisionRefNo: editRefNo.trim() || null,
        validFrom: new Date(editFrom).toISOString(),
        validTo: new Date(`${editTo}T23:59:59Z`).toISOString(),
      });
      setEditItem(null);
      setNotice('Đã cập nhật ủy quyền phê duyệt.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleRevoke = async (id: string) => {
    if (!window.confirm('Thu hồi hiệu lực ủy quyền ký duyệt này ngay lập tức?')) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/admin/delegations/${id}`);
      setNotice('Đã thu hồi hiệu lực ủy quyền.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  return (
    <div className="space-y-6">
      <div>
        <h1 className="text-xl font-bold text-slate-900">Ủy quyền Phê duyệt Ban Giám hiệu (Điều 11.2.a — BR-16)</h1>
        <p className="text-sm text-slate-500 mt-0.5">
          Hiệu trưởng phân công/ủy quyền cho Phó Hiệu trưởng ký duyệt theo lĩnh vực và thời hạn cụ thể.
        </p>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {users.length > 0 && (
        <form onSubmit={handleCreate} className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
          <div className="font-semibold text-sm text-slate-800 flex items-center gap-2">
            <UserCheck className="w-4 h-4 text-[#0B3D91]" />
            Tạo bản ghi ủy quyền mới
          </div>
          <div className="grid grid-cols-1 md:grid-cols-3 gap-3">
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Người ủy quyền (Ban Giám hiệu)</label>
              <select required value={delegatorId} onChange={(e) => setDelegatorId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                {users.filter((u) => u.roles.some((r) => r.roleCode === 'RECTOR')).map((u) => (
                  <option key={u.id} value={u.id}>{u.employeeCode} — {u.fullName}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Người được ủy quyền (Phó Hiệu trưởng)</label>
              <select required value={delegateId} onChange={(e) => setDelegateId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                {users.filter((u) => u.id !== delegatorId).map((u) => (
                  <option key={u.id} value={u.id}>{u.employeeCode} — {u.fullName}</option>
                ))}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Phạm vi ủy quyền</label>
              <select value={scope} onChange={(e) => setScope(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                {SCOPES.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
              </select>
            </div>
          </div>

          <div className="grid grid-cols-1 md:grid-cols-3 gap-3 items-end">
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Số Quyết định / Văn bản ủy quyền</label>
              <input value={decisionRefNo} onChange={(e) => setDecisionRefNo(e.target.value)} placeholder="VD: 125/UQ-ĐHNT" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Hiệu lực từ ngày</label>
              <input type="date" required value={validFrom} onChange={(e) => setValidFrom(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-600 mb-1">Đến hết ngày</label>
              <input type="date" required value={validTo} onChange={(e) => setValidTo(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
            </div>
          </div>

          <div className="flex justify-end">
            <button type="submit" className="px-4 py-2 bg-[#0B3D91] hover:bg-[#072A66] text-white text-sm font-semibold rounded-lg flex items-center gap-1.5 cursor-pointer">
              <Plus className="w-4 h-4" /> Lưu ủy quyền
            </button>
          </div>
        </form>
      )}

      <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
        <table className="w-full text-sm text-left">
          <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
            <tr>
              <th className="px-4 py-3">Người ủy quyền</th>
              <th className="px-4 py-3">Người nhận ủy quyền</th>
              <th className="px-4 py-3">Phạm vi & Số VB</th>
              <th className="px-4 py-3">Thời hạn</th>
              <th className="px-4 py-3">Trạng thái</th>
              <th className="px-4 py-3 text-right">Thao tác</th>
            </tr>
          </thead>
          <tbody className="divide-y divide-slate-100">
            {items.length === 0 ? (
              <tr>
                <td colSpan={6} className="px-4 py-8 text-center text-slate-400">Chưa có bản ghi ủy quyền nào.</td>
              </tr>
            ) : (
              items.map((d) => (
                <tr key={d.id} className="hover:bg-slate-50/70 transition-colors">
                  <td className="px-4 py-3 font-medium whitespace-nowrap">{d.delegatorName}</td>
                  <td className="px-4 py-3 font-medium text-[#0B3D91] whitespace-nowrap">{d.delegateName}</td>
                  <td className="px-4 py-3 min-w-[200px]">
                    <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-medium bg-slate-100 text-slate-700 border border-slate-200 rounded-full">{viEnum(d.scope, DELEGATION_SCOPE_VI)}</span>
                    {d.decisionRefNo && <div className="text-xs text-slate-500 mt-1">VB: {d.decisionRefNo}</div>}
                  </td>
                  <td className="px-4 py-3 text-xs text-slate-600 whitespace-nowrap tabular-nums">
                    {new Date(d.validFrom).toLocaleDateString('vi-VN')} → {new Date(d.validTo).toLocaleDateString('vi-VN')}
                  </td>
                  <td className="px-4 py-3 whitespace-nowrap">
                    <span className={`inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold rounded-full border ${d.isCurrentlyActive ? 'bg-emerald-50 text-emerald-700 border-emerald-200' : d.isRevoked ? 'bg-rose-50 text-rose-700 border-rose-200' : 'bg-slate-100 text-slate-500 border-slate-200'}`}>
                      {d.isCurrentlyActive ? 'Đang hiệu lực' : d.isRevoked ? 'Đã thu hồi' : 'Hết hạn'}
                    </span>
                  </td>
                  <td className="px-4 py-3 text-right whitespace-nowrap">
                    <div className="inline-flex items-center gap-1">
                      <button onClick={() => void openDetail(d.id)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                        <Eye className="w-4 h-4" />
                      </button>
                      {!d.isRevoked && (
                        <>
                          <button onClick={() => openEdit(d)} title="Chỉnh sửa ủy quyền" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer">
                            <Pencil className="w-4 h-4" />
                          </button>
                          <button onClick={() => void handleRevoke(d.id)} title="Thu hồi ủy quyền" className="p-1.5 text-rose-600 hover:bg-rose-50 rounded-lg cursor-pointer">
                            <Ban className="w-4 h-4" />
                          </button>
                        </>
                      )}
                    </div>
                  </td>
                </tr>
              ))
            )}
          </tbody>
        </table>
      </div>

      {detailItem && (
        <Modal title="Chi tiết ủy quyền phê duyệt" subtitle={detailItem.decisionRefNo ? `Văn bản: ${detailItem.decisionRefNo}` : undefined} onClose={() => setDetailItem(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Người ủy quyền:</span><div className="font-bold mt-0.5">{detailItem.delegatorName} ({detailItem.delegatorCode})</div></div>
            <div><span className="text-slate-500">Người nhận ủy quyền:</span><div className="font-bold text-[#0B3D91] mt-0.5">{detailItem.delegateName} ({detailItem.delegateCode})</div></div>
            <div><span className="text-slate-500">Phạm vi ủy quyền:</span><div className="font-semibold mt-0.5">{viEnum(detailItem.scope, DELEGATION_SCOPE_VI)}</div></div>
            <div><span className="text-slate-500">Số quyết định:</span><div className="font-mono font-semibold mt-0.5">{detailItem.decisionRefNo ?? '—'}</div></div>
            <div><span className="text-slate-500">Hiệu lực từ:</span><div className="font-semibold mt-0.5">{new Date(detailItem.validFrom).toLocaleString('vi-VN')}</div></div>
            <div><span className="text-slate-500">Hiệu lực đến:</span><div className="font-semibold mt-0.5">{new Date(detailItem.validTo).toLocaleString('vi-VN')}</div></div>
          </div>
        </Modal>
      )}

      {editItem && (
        <Modal title="Chỉnh sửa ủy quyền phê duyệt" subtitle={`${editItem.delegatorName} → ${editItem.delegateName}`} onClose={() => setEditItem(null)}>
          <form onSubmit={handleUpdate} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Phạm vi ủy quyền</label>
              <select value={editScope} onChange={(e) => setEditScope(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                {SCOPES.map((s) => <option key={s.value} value={s.value}>{s.label}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Số Quyết định / Văn bản</label>
              <input value={editRefNo} onChange={(e) => setEditRefNo(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Hiệu lực từ ngày</label>
                <input type="date" required value={editFrom} onChange={(e) => setEditFrom(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đến hết ngày</label>
                <input type="date" required value={editTo} onChange={(e) => setEditTo(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditItem(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
