import React, { useEffect, useState } from 'react';
import { Building2, Eye, MapPin, Pencil, Plus, Trash2 } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { LOCATION_TYPE_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { Modal } from '../components/DetailModal';
import {
  ASSET_STATUS_LABELS,
  type AssignableUserItem,
  type LocationDetailResponse,
  type LocationItem,
  type OrgUnitDetailResponse,
  type OrganizationUnit,
} from '../types/api';

const money = (v: number) => `${Math.round(v).toLocaleString('vi-VN')} đ`;

export function OrganizationPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [locations, setLocations] = useState<LocationItem[]>([]);
  const [assignableUsers, setAssignableUsers] = useState<AssignableUserItem[]>([]);
  const [tab, setTab] = useState<'units' | 'locations'>('locations');
  const [filterBuildingId, setFilterBuildingId] = useState<string>('ALL');
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Add unit form
  const [unitCode, setUnitCode] = useState('');
  const [unitName, setUnitName] = useState('');
  const [parentUnitId, setParentUnitId] = useState('');
  const [isIndependent, setIsIndependent] = useState(false);

  // Add room form: Chọn tòa nhà G1-G8 / NDN -> nhập số phòng (301, 302, 405...)
  const [selectedBuildingId, setSelectedBuildingId] = useState('');
  const [roomNumber, setRoomNumber] = useState('');
  const [roomCustomTitle, setRoomCustomTitle] = useState('');
  const [locUnitId, setLocUnitId] = useState('');
  const [locCustodianId, setLocCustodianId] = useState('');
  const [locType, setLocType] = useState<'ROOM' | 'LAB' | 'WAREHOUSE'>('ROOM');
  const [isShared, setIsShared] = useState(true);

  // Detail & Edit modals
  const [locDetail, setLocDetail] = useState<LocationDetailResponse | null>(null);
  const [editLoc, setEditLoc] = useState<LocationItem | null>(null);
  const [editLocName, setEditLocName] = useState('');
  const [editLocUnitId, setEditLocUnitId] = useState('');
  const [editLocCustodianId, setEditLocCustodianId] = useState('');
  const [editLocParentId, setEditLocParentId] = useState('');
  const [editLocType, setEditLocType] = useState<LocationItem['locationType']>('ROOM');
  const [editLocShared, setEditLocShared] = useState(true);
  const [editLocActive, setEditLocActive] = useState(true);

  const [unitDetail, setUnitDetail] = useState<OrgUnitDetailResponse | null>(null);
  const [editUnit, setEditUnit] = useState<OrganizationUnit | null>(null);
  const [editUnitName, setEditUnitName] = useState('');
  const [editUnitParentId, setEditUnitParentId] = useState('');
  const [editUnitIndep, setEditUnitIndep] = useState(false);
  const [editUnitActive, setEditUnitActive] = useState(true);

  const buildings = locations
    .filter((l) => l.locationType === 'BUILDING')
    .sort((a, b) => a.code.localeCompare(b.code));

  const selectedBuilding = buildings.find((b) => b.id === selectedBuildingId) ?? buildings[0];

  const fetchOrgData = async () => {
    const [uRes, lRes, usrRes] = await Promise.all([
      api.get<OrganizationUnit[]>('/org-units'),
      api.get<LocationItem[]>('/locations'),
      isAdmin ? api.get<AssignableUserItem[]>('/transfers/assignable-users') : Promise.resolve({ data: [] as AssignableUserItem[] }),
    ]);
    return { units: uRes.data, locations: lRes.data, users: usrRes.data };
  };

  const applyOrgData = (unitList: OrganizationUnit[], locationList: LocationItem[], userList: AssignableUserItem[]) => {
    setUnits(unitList);
    setLocations(locationList);
    if (isAdmin) setAssignableUsers(userList);
    if (unitList.length > 0) {
      const ht = unitList.find((u) => u.code === 'P_HTCNTT') ?? unitList[0];
      setLocUnitId((prev) => prev || ht.id);
    }
    const bldgs = locationList.filter((l) => l.locationType === 'BUILDING').sort((a, b) => a.code.localeCompare(b.code));
    if (bldgs.length > 0) {
      setSelectedBuildingId((prev) => prev || bldgs[0].id);
    }
  };

  const loadData = async () => {
    try {
      const data = await fetchOrgData();
      applyOrgData(data.units, data.locations, data.users);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    fetchOrgData()
      .then((data) => {
        if (!active) return;
        applyOrgData(data.units, data.locations, data.users);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, []);

  const normalizedRoomNo = roomNumber.trim().toUpperCase().replace(/\s+/g, '');
  const generatedCode = selectedBuilding && normalizedRoomNo ? `${selectedBuilding.code}_${normalizedRoomNo}` : '';
  const generatedLabel =
    selectedBuilding && normalizedRoomNo
      ? roomCustomTitle.trim()
        ? `${roomCustomTitle.trim()} (${selectedBuilding.code}.${normalizedRoomNo})`
        : `${locType === 'LAB' ? 'Phòng Lab' : locType === 'WAREHOUSE' ? 'Kho' : 'Phòng'} ${selectedBuilding.code}.${normalizedRoomNo}`
      : '';

  const handleCreateUnit = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      await api.post('/org-units', {
        code: unitCode,
        name: unitName,
        parentUnitId: parentUnitId || null,
        level: parentUnitId ? 'SUB_UNIT' : 'AFFILIATED_UNIT',
        isIndependentAccounting: isIndependent,
      });
      setUnitCode('');
      setUnitName('');
      setIsIndependent(false);
      setNotice('Đã thêm đơn vị mới thành công.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCreateRoom = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!selectedBuilding || !normalizedRoomNo) {
      setError('Vui lòng chọn tòa nhà (G1–G8 hoặc NDN) và nhập số phòng (VD: 301, 302, 405).');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.post('/locations', {
        code: generatedCode,
        name: generatedLabel,
        unitId: locUnitId,
        parentLocationId: selectedBuilding.id,
        locationType: locType,
        isSharedFacility: isShared,
        custodianUserId: locCustodianId || null,
      });
      setNotice(`Đã tạo phòng ${generatedLabel} (Mã: ${generatedCode}) thuộc ${selectedBuilding.name}.`);
      setRoomNumber('');
      setRoomCustomTitle('');
      setLocCustodianId('');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openLocationDetail = async (id: string) => {
    setError(null);
    try {
      const { data } = await api.get<LocationDetailResponse>(`/locations/${id}`);
      setLocDetail(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditLocation = (l: LocationItem) => {
    setEditLoc(l);
    setEditLocName(l.name);
    setEditLocUnitId(l.unitId);
    setEditLocCustodianId(l.custodianUserId ?? '');
    setEditLocParentId(l.parentLocationId ?? '');
    setEditLocType(l.locationType);
    setEditLocShared(l.isSharedFacility);
    setEditLocActive(l.isActive);
  };

  const handleUpdateLocation = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editLoc) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/locations/${editLoc.id}`, {
        name: editLocName,
        unitId: editLocUnitId,
        parentLocationId: editLocParentId || null,
        locationType: editLocType,
        isSharedFacility: editLocShared,
        isActive: editLocActive,
        custodianUserId: editLocCustodianId || null,
      });
      setEditLoc(null);
      setNotice(`Đã cập nhật địa điểm ${editLoc.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteLocation = async (l: LocationItem) => {
    if (!window.confirm(`Xác nhận xóa địa điểm "${l.code} — ${l.name}"?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/locations/${l.id}`);
      setNotice(`Đã xóa địa điểm ${l.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openUnitDetail = async (id: string) => {
    setError(null);
    try {
      const { data } = await api.get<OrgUnitDetailResponse>(`/org-units/${id}`);
      setUnitDetail(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditUnit = (u: OrganizationUnit) => {
    setEditUnit(u);
    setEditUnitName(u.name);
    setEditUnitParentId(u.parentUnitId ?? '');
    setEditUnitIndep(u.isIndependentAccounting);
    setEditUnitActive(u.isActive);
  };

  const handleUpdateUnit = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editUnit) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/org-units/${editUnit.id}`, {
        name: editUnitName,
        parentUnitId: editUnitParentId || null,
        level: editUnit.level === 'UNIVERSITY' ? 'UNIVERSITY' : editUnitParentId ? 'SUB_UNIT' : 'AFFILIATED_UNIT',
        isIndependentAccounting: editUnitIndep,
        isActive: editUnitActive,
      });
      setEditUnit(null);
      setNotice(`Đã cập nhật đơn vị ${editUnit.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteUnit = async (u: OrganizationUnit) => {
    if (!window.confirm(`Xác nhận xóa đơn vị "${u.code} — ${u.name}"?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/org-units/${u.id}`);
      setNotice(`Đã xóa đơn vị ${u.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const filteredLocations = locations.filter((l) => {
    if (filterBuildingId === 'ALL') return true;
    return l.id === filterBuildingId || l.parentLocationId === filterBuildingId;
  });

  return (
    <div className="space-y-5">
      <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
        <div className="min-w-0">
          <h1 className="text-xl font-bold text-slate-900">Cơ cấu Đơn vị & Tòa nhà, Phòng học NTU</h1>
          <p className="text-sm text-slate-500 mt-0.5">
            Hệ thống 9 khu nhà chuẩn Trường ĐH Nha Trang (<strong>G1 – G8</strong> & <strong>NDN — Nhà Đa năng</strong>) và cơ cấu đơn vị theo QĐ 686/2026.
          </p>
        </div>

        <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
          <button
            onClick={() => setTab('locations')}
            className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${
              tab === 'locations' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            <MapPin className="w-4 h-4 shrink-0" />
            Tòa nhà & Phòng ({locations.length})
          </button>
          <button
            onClick={() => setTab('units')}
            className={`px-3.5 py-1.5 text-sm font-medium rounded-md flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${
              tab === 'units' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'
            }`}
          >
            <Building2 className="w-4 h-4 shrink-0" />
            Đơn vị ({units.length})
          </button>
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {tab === 'locations' ? (
        <div className="space-y-4">
          {isAdmin && (
            <form onSubmit={handleCreateRoom} className="bg-white rounded-xl border border-slate-200 p-5 space-y-4">
              <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
                <div className="text-sm font-bold text-slate-900">
                  Thêm Phòng nhanh theo Khu nhà (Chọn G1–G8 / NDN ➔ Nhập số phòng)
                </div>
                {generatedCode && (
                  <div className="text-xs px-3 py-1 rounded-full bg-blue-50 text-[#0B3D91] font-semibold">
                    Tự sinh: <span className="font-mono">{generatedCode}</span> — {generatedLabel}
                  </div>
                )}
              </div>

              <div className="grid grid-cols-1 md:grid-cols-6 gap-3 items-end">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">1. Chọn Tòa nhà *</label>
                  <select
                    required
                    value={selectedBuilding?.id ?? ''}
                    onChange={(e) => setSelectedBuildingId(e.target.value)}
                    className="w-full px-3 py-2 text-sm font-semibold border border-slate-300 rounded-lg bg-white text-[#0B3D91]"
                  >
                    {buildings.map((b) => (
                      <option key={b.id} value={b.id}>
                        {b.code} — {b.name}
                      </option>
                    ))}
                  </select>
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">2. Nhập Số phòng *</label>
                  <input
                    required
                    value={roomNumber}
                    onChange={(e) => setRoomNumber(e.target.value)}
                    placeholder="VD: 301, 302, 405..."
                    className="w-full px-3 py-2 text-sm font-mono font-semibold border border-slate-300 rounded-lg"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Loại phòng</label>
                  <select
                    value={locType}
                    onChange={(e) => setLocType(e.target.value as 'ROOM' | 'LAB' | 'WAREHOUSE')}
                    className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
                  >
                    <option value="ROOM">Phòng học / Họp</option>
                    <option value="LAB">Phòng Thí nghiệm / Lab</option>
                    <option value="WAREHOUSE">Kho lưu trữ</option>
                  </select>
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Tên mô tả thêm (tùy chọn)</label>
                  <input
                    value={roomCustomTitle}
                    onChange={(e) => setRoomCustomTitle(e.target.value)}
                    placeholder="VD: Lab IoT, Hội trường..."
                    className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg"
                  />
                </div>

                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị quản lý</label>
                  <select
                    value={locUnitId}
                    onChange={(e) => setLocUnitId(e.target.value)}
                    className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white"
                  >
                    {units.map((u) => (
                      <option key={u.id} value={u.id}>
                        {u.code} — {u.name}
                      </option>
                    ))}
                  </select>
                </div>

                <button
                  type="submit"
                  className="px-3.5 py-2 bg-[#0B3D91] hover:bg-[#072A66] text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-1.5 cursor-pointer"
                >
                  <Plus className="w-4 h-4" /> Thêm phòng
                </button>
              </div>

              <div className="flex flex-wrap items-center justify-between gap-3">
                <label className="inline-flex items-center gap-2 text-xs text-slate-600 cursor-pointer">
                  <input type="checkbox" checked={isShared} onChange={(e) => setIsShared(e.target.checked)} />
                  <span>Phòng dùng chung (Giảng đường / Hội trường / Lab dùng chung)</span>
                </label>
                <div className="flex items-center gap-2 text-xs">
                  <span className="font-semibold text-slate-700 whitespace-nowrap">KTV / Cán bộ phụ trách phòng:</span>
                  <select
                    value={locCustodianId}
                    onChange={(e) => setLocCustodianId(e.target.value)}
                    className="px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white min-w-[220px]"
                  >
                    <option value="">-- Chưa phân công --</option>
                    {assignableUsers.map((u) => (
                      <option key={u.userId} value={u.userId}>{u.employeeCode} — {u.fullName} ({u.unitName})</option>
                    ))}
                  </select>
                </div>
              </div>
            </form>
          )}

          {/* Thanh lọc nhanh theo từng khu nhà G1-G8 & NDN */}
          <div className="flex flex-wrap items-center gap-1.5">
            <button
              onClick={() => setFilterBuildingId('ALL')}
              className={`px-3 py-1.5 text-xs font-semibold rounded-lg border cursor-pointer ${
                filterBuildingId === 'ALL' ? 'bg-[#0B3D91] text-white border-[#0B3D91]' : 'bg-white text-slate-700 border-slate-300'
              }`}
            >
              Tất cả ({locations.length})
            </button>
            {buildings.map((b) => (
              <button
                key={b.id}
                onClick={() => setFilterBuildingId(b.id)}
                className={`px-3 py-1.5 text-xs font-semibold rounded-lg border cursor-pointer ${
                  filterBuildingId === b.id ? 'bg-[#0B3D91] text-white border-[#0B3D91]' : 'bg-white text-slate-700 border-slate-300 hover:bg-slate-50'
                }`}
              >
                {b.code}
              </button>
            ))}
          </div>

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã phòng / Khu</th>
                  <th className="px-4 py-3">Tên địa điểm</th>
                  <th className="px-4 py-3">Thuộc tòa nhà</th>
                  <th className="px-4 py-3">Loại</th>
                  <th className="px-4 py-3">Đơn vị quản lý</th>
                  <th className="px-4 py-3">Phụ trách phòng (KTV)</th>
                  <th className="px-4 py-3">Dùng chung</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {filteredLocations.map((l) => (
                  <tr key={l.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{l.code}</td>
                    <td className="px-4 py-3 font-medium text-slate-900 min-w-[220px]">
                      {l.locationType !== 'BUILDING' && l.parentLocationId ? '↳ ' : ''}
                      {l.name}
                    </td>
                    <td className="px-4 py-3 text-xs text-slate-500 whitespace-nowrap">{l.parentLocationName ?? 'Khu nhà chính'}</td>
                    <td className="px-4 py-3 text-xs font-semibold text-slate-600 whitespace-nowrap">{viEnum(l.locationType, LOCATION_TYPE_VI)}</td>
                    <td className="px-4 py-3 text-xs text-slate-600 min-w-[160px]">{l.unitName}</td>
                    <td className="px-4 py-3 text-xs text-teal-700 font-medium whitespace-nowrap">
                      {l.custodianUserName ?? <span className="text-slate-400 font-normal">—</span>}
                    </td>
                    <td className="px-4 py-3 whitespace-nowrap">
                      {l.isSharedFacility && (
                        <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-blue-50 text-blue-700 border border-blue-200 rounded-full">
                          Dùng chung
                        </span>
                      )}
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => void openLocationDetail(l.id)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                          <Eye className="w-4 h-4" />
                        </button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openEditLocation(l)} title="Sửa địa điểm" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer">
                              <Pencil className="w-4 h-4" />
                            </button>
                            <button onClick={() => void handleDeleteLocation(l)} title="Xóa địa điểm" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer">
                              <Trash2 className="w-4 h-4" />
                            </button>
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
      ) : (
        <div className="space-y-4">
          {isAdmin && (
            <form onSubmit={handleCreateUnit} className="bg-white rounded-xl border border-slate-200 p-4 grid grid-cols-1 md:grid-cols-6 gap-3 items-end">
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Mã đơn vị *</label>
                <input required value={unitCode} onChange={(e) => setUnitCode(e.target.value)} placeholder="VD: K_CK" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
              </div>
              <div className="md:col-span-2">
                <label className="block text-xs font-semibold text-slate-600 mb-1">Tên đơn vị *</label>
                <input required value={unitName} onChange={(e) => setUnitName(e.target.value)} placeholder="VD: Khoa Cơ khí" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-600 mb-1">Đơn vị cấp trên</label>
                <select value={parentUnitId} onChange={(e) => setParentUnitId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  <option value="">-- Không có --</option>
                  {units.map((u) => (
                    <option key={u.id} value={u.id}>{u.code} - {u.name}</option>
                  ))}
                </select>
              </div>
              <label className="flex items-center gap-2 text-xs text-slate-700 py-2 cursor-pointer">
                <input type="checkbox" checked={isIndependent} onChange={(e) => setIsIndependent(e.target.checked)} />
                <span>Hạch toán độc lập</span>
              </label>
              <button type="submit" className="px-3 py-2 bg-[#0B3D91] text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-1 cursor-pointer">
                <Plus className="w-4 h-4" /> Thêm đơn vị
              </button>
            </form>
          )}

          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã</th>
                  <th className="px-4 py-3">Tên đơn vị</th>
                  <th className="px-4 py-3">Trực thuộc</th>
                  <th className="px-4 py-3">Phân loại kế toán</th>
                  <th className="px-4 py-3 text-right">Nhân sự / Phòng</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {units.map((u) => (
                  <tr key={u.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{u.code}</td>
                    <td className="px-4 py-3 font-medium text-slate-900 min-w-[200px]">
                      {u.level === 'SUB_UNIT' ? '↳ ' : ''}
                      {u.name}
                    </td>
                    <td className="px-4 py-3 text-xs text-slate-500 whitespace-nowrap">{u.parentUnitName ?? 'Cấp Trường'}</td>
                    <td className="px-4 py-3 whitespace-nowrap">
                      {u.isIndependentAccounting ? (
                        <span className="inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold bg-teal-50 text-teal-700 border border-teal-200 rounded-full">
                          Hạch toán độc lập (Tự công khai)
                        </span>
                      ) : (
                        <span className="text-xs text-slate-500 whitespace-nowrap">Đơn vị thuộc Trường</span>
                      )}
                    </td>
                    <td className="px-4 py-3 text-right text-xs text-slate-600 whitespace-nowrap tabular-nums">
                      {u.userCount} CB · {u.locationCount} phòng
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => void openUnitDetail(u.id)} title="Xem chi tiết đơn vị" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer">
                          <Eye className="w-4 h-4" />
                        </button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openEditUnit(u)} title="Sửa đơn vị" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer">
                              <Pencil className="w-4 h-4" />
                            </button>
                            <button onClick={() => void handleDeleteUnit(u)} title="Xóa đơn vị" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer">
                              <Trash2 className="w-4 h-4" />
                            </button>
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

      {/* Modal: Chi tiết Địa điểm */}
      {locDetail && (
        <Modal
          title={`Chi tiết địa điểm: ${locDetail.location.code}`}
          subtitle={locDetail.location.name}
          onClose={() => setLocDetail(null)}
          maxWidthClass="max-w-2xl"
        >
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-3.5 rounded-lg">
            <div><span className="text-slate-500">Loại địa điểm:</span> <strong>{viEnum(locDetail.location.locationType, LOCATION_TYPE_VI)}</strong></div>
            <div><span className="text-slate-500">Thuộc khu nhà:</span> <strong>{locDetail.location.parentLocationName ?? 'Khu nhà chính'}</strong></div>
            <div><span className="text-slate-500">Đơn vị quản lý:</span> <strong>{locDetail.location.unitName}</strong></div>
            <div><span className="text-slate-500">Tính chất:</span> <strong>{locDetail.location.isSharedFacility ? 'Dùng chung toàn Trường' : 'Quản lý riêng đơn vị'}</strong></div>
            <div className="col-span-2"><span className="text-slate-500">KTV / Cán bộ phụ trách phòng:</span> <strong className="text-teal-700">{locDetail.location.custodianUserName ?? 'Chưa phân công'}</strong></div>
          </div>

          {locDetail.childRooms.length > 0 && (
            <div>
              <div className="text-xs font-bold text-slate-700 mb-2">Các phòng trực thuộc ({locDetail.childRooms.length})</div>
              <div className="flex flex-wrap gap-1.5">
                {locDetail.childRooms.map((r) => (
                  <span key={r.id} className="px-2.5 py-1 text-xs rounded-lg bg-blue-50 text-[#0B3D91] font-medium">
                    <span className="font-mono font-bold">{r.code}</span> — {r.name}
                  </span>
                ))}
              </div>
            </div>
          )}

          <div>
            <div className="text-xs font-bold text-slate-700 mb-2">Tài sản đang đặt tại địa điểm ({locDetail.assets.length})</div>
            {locDetail.assets.length === 0 ? (
              <p className="text-xs text-slate-400 italic">Chưa có tài sản nào được bố trí tại đây.</p>
            ) : (
              <div className="border border-slate-200 rounded-lg overflow-x-auto">
                <table className="w-full text-xs text-left">
                  <thead className="bg-slate-50 text-slate-500">
                    <tr><th className="px-3 py-2">Mã TS</th><th className="px-3 py-2">Tên tài sản</th><th className="px-3 py-2">Trạng thái</th><th className="px-3 py-2 text-right">Nguyên giá</th></tr>
                  </thead>
                  <tbody className="divide-y divide-slate-100">
                    {locDetail.assets.map((a) => (
                      <tr key={a.id}>
                        <td className="px-3 py-2 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{a.assetCode}</td>
                        <td className="px-3 py-2 min-w-[160px]">{a.name}</td>
                        <td className="px-3 py-2 whitespace-nowrap"><span className={`inline-flex items-center whitespace-nowrap px-2 py-0.5 text-[11px] font-semibold rounded-full border ${ASSET_STATUS_LABELS[a.status]?.color}`}>{ASSET_STATUS_LABELS[a.status]?.label ?? a.status}</span></td>
                        <td className="px-3 py-2 text-right font-mono whitespace-nowrap tabular-nums">{money(a.originalCost)}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </div>
        </Modal>
      )}

      {/* Modal: Sửa Địa điểm */}
      {editLoc && (
        <Modal title={`Chỉnh sửa địa điểm: ${editLoc.code}`} onClose={() => setEditLoc(null)}>
          <form onSubmit={handleUpdateLocation} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên địa điểm / phòng *</label>
              <input required value={editLocName} onChange={(e) => setEditLocName(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Thuộc tòa nhà</label>
                <select value={editLocParentId} onChange={(e) => setEditLocParentId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                  <option value="">-- Khu nhà chính --</option>
                  {buildings.filter((b) => b.id !== editLoc.id).map((b) => (
                    <option key={b.id} value={b.id}>{b.code} — {b.name}</option>
                  ))}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Loại địa điểm</label>
                <select value={editLocType} onChange={(e) => setEditLocType(e.target.value as LocationItem['locationType'])} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                  <option value="BUILDING">Tòa nhà</option>
                  <option value="ROOM">Phòng học / Họp</option>
                  <option value="LAB">Phòng Thí nghiệm / Lab</option>
                  <option value="WAREHOUSE">Kho lưu trữ</option>
                </select>
              </div>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị quản lý</label>
              <select value={editLocUnitId} onChange={(e) => setEditLocUnitId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">KTV / Cán bộ trực tiếp phụ trách phòng</label>
              <select value={editLocCustodianId} onChange={(e) => setEditLocCustodianId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                <option value="">-- Chưa phân công / Bàn giao trống --</option>
                {assignableUsers.map((u) => (
                  <option key={u.userId} value={u.userId}>{u.employeeCode} — {u.fullName} ({u.unitName})</option>
                ))}
              </select>
            </div>
            <div className="flex gap-5 pt-1 text-xs">
              <label className="flex items-center gap-2 cursor-pointer">
                <input type="checkbox" checked={editLocShared} onChange={(e) => setEditLocShared(e.target.checked)} /> Dùng chung toàn Trường
              </label>
              <label className="flex items-center gap-2 cursor-pointer">
                <input type="checkbox" checked={editLocActive} onChange={(e) => setEditLocActive(e.target.checked)} /> Đang hoạt động
              </label>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditLoc(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}

      {/* Modal: Chi tiết Đơn vị */}
      {unitDetail && (
        <Modal
          title={`Chi tiết đơn vị: ${unitDetail.unit.code}`}
          subtitle={unitDetail.unit.name}
          onClose={() => setUnitDetail(null)}
          maxWidthClass="max-w-2xl"
        >
          <div className="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
            <div className="bg-slate-50 p-3 rounded-lg"><div className="text-slate-500">Nhân sự</div><div className="text-lg font-bold text-[#0B3D91]">{unitDetail.unit.userCount}</div></div>
            <div className="bg-slate-50 p-3 rounded-lg"><div className="text-slate-500">Phòng/Khu</div><div className="text-lg font-bold text-emerald-700">{unitDetail.unit.locationCount}</div></div>
            <div className="bg-slate-50 p-3 rounded-lg"><div className="text-slate-500">Tài sản quản lý</div><div className="text-lg font-bold text-amber-700">{unitDetail.assetCount}</div></div>
            <div className="bg-slate-50 p-3 rounded-lg"><div className="text-slate-500">Hạch toán</div><div className="font-bold mt-1">{unitDetail.unit.isIndependentAccounting ? 'Độc lập' : 'Phụ thuộc'}</div></div>
          </div>
          {unitDetail.childUnits.length > 0 && (
            <div>
              <div className="text-xs font-bold text-slate-700 mb-1.5">Đơn vị trực thuộc ({unitDetail.childUnits.length})</div>
              <div className="flex flex-wrap gap-1.5">
                {unitDetail.childUnits.map((c) => (
                  <span key={c.id} className="px-2.5 py-1 text-xs rounded-lg bg-slate-100 text-slate-700">{c.code} — {c.name}</span>
                ))}
              </div>
            </div>
          )}
          <div>
            <div className="text-xs font-bold text-slate-700 mb-1.5">Địa điểm trực thuộc ({unitDetail.locations.length})</div>
            {unitDetail.locations.length === 0 ? (
              <p className="text-xs text-slate-400 italic">Không có địa điểm trực thuộc.</p>
            ) : (
              <div className="flex flex-wrap gap-1.5">
                {unitDetail.locations.map((l) => (
                  <span key={l.id} className="px-2.5 py-1 text-xs rounded-lg bg-blue-50 text-[#0B3D91]">{l.code} — {l.name}</span>
                ))}
              </div>
            )}
          </div>
        </Modal>
      )}

      {/* Modal: Sửa Đơn vị */}
      {editUnit && (
        <Modal title={`Chỉnh sửa đơn vị: ${editUnit.code}`} onClose={() => setEditUnit(null)}>
          <form onSubmit={handleUpdateUnit} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên đơn vị *</label>
              <input required value={editUnitName} onChange={(e) => setEditUnitName(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị cấp trên</label>
              <select value={editUnitParentId} onChange={(e) => setEditUnitParentId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                <option value="">-- Cấp Trường --</option>
                {units.filter((u) => u.id !== editUnit.id).map((u) => (
                  <option key={u.id} value={u.id}>{u.code} — {u.name}</option>
                ))}
              </select>
            </div>
            <div className="flex gap-5 pt-1 text-xs">
              <label className="flex items-center gap-2 cursor-pointer">
                <input type="checkbox" checked={editUnitIndep} onChange={(e) => setEditUnitIndep(e.target.checked)} /> Hạch toán độc lập (Tự công khai)
              </label>
              <label className="flex items-center gap-2 cursor-pointer">
                <input type="checkbox" checked={editUnitActive} onChange={(e) => setEditUnitActive(e.target.checked)} /> Đang hoạt động
              </label>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditUnit(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
