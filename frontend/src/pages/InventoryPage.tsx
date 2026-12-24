import React, { useEffect, useState } from 'react';
import { useSearchParams } from 'react-router-dom';
import { Boxes, Eye, KeyRound, Layers, Pencil, Plus, Scale, Tag, Trash2 } from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { ASSET_CLASS_VI, QUOTA_CATEGORY_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { Modal } from '../components/DetailModal';
import type {
  AssetCategory,
  AssetClass,
  AssetItem,
  AssetModel,
  AssignableUserItem,
  ConsumableBatchDetailResponse,
  ConsumableBatchItem,
  OrganizationUnit,
  QuotaStandard,
  SoftwareLicenseDetailResponse,
  SoftwareLicenseItem,
} from '../types/api';

interface FinanceConfirmerOption {
  id?: string;
  userId?: string;
  employeeCode: string;
  fullName: string;
  unitName: string;
}

const fmtVnd = (n: number) => `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;

const TX_TYPE_VI: Record<string, string> = {
  STOCK_IN: 'Nhập kho',
  STOCK_OUT_USE: 'Xuất sử dụng',
  EXPIRED_DISPOSAL: 'Hủy bỏ hết hạn (BR-09)',
};

export function InventoryPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const canUseOrAssign = hasRole('INFRA_IT_ADMIN', 'UNIT_MANAGER', 'FINANCE_STAFF', 'RECTOR', 'ASSET_TECHNICIAN');
  const canDisposeExpired = hasRole('INFRA_IT_ADMIN', 'FINANCE_STAFF', 'RECTOR');
  const [searchParams] = useSearchParams();
  const initialTab = searchParams.get('tab');
  const validTabs = ['consumables', 'licenses', 'quotas', 'categories', 'models'] as const;
  type InvTab = (typeof validTabs)[number];
  const [tab, setTab] = useState<InvTab>(
    validTabs.includes(initialTab as InvTab) ? (initialTab as InvTab) : 'consumables'
  );

  const [consumables, setConsumables] = useState<ConsumableBatchItem[]>([]);
  const [licenses, setLicenses] = useState<SoftwareLicenseItem[]>([]);
  const [quotas, setQuotas] = useState<QuotaStandard[]>([]);
  const [categories, setCategories] = useState<AssetCategory[]>([]);
  const [models, setModels] = useState<AssetModel[]>([]);
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [assets, setAssets] = useState<AssetItem[]>([]);
  const [assignableUsers, setAssignableUsers] = useState<AssignableUserItem[]>([]);
  const [financeUsers, setFinanceUsers] = useState<FinanceConfirmerOption[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Detail modals
  const [consumableDetail, setConsumableDetail] = useState<ConsumableBatchDetailResponse | null>(null);
  const [licenseDetail, setLicenseDetail] = useState<SoftwareLicenseDetailResponse | null>(null);
  const [quotaDetail, setQuotaDetail] = useState<QuotaStandard | null>(null);
  const [catDetail, setCatDetail] = useState<AssetCategory | null>(null);
  const [modelDetail, setModelDetail] = useState<AssetModel | null>(null);

  // Confirm Disposal Modal (BR-09)
  const [disposeBatch, setDisposeBatch] = useState<ConsumableBatchItem | null>(null);
  const [disposeQty, setDisposeQty] = useState('1');
  const [disposeReason, setDisposeReason] = useState('Hủy bỏ vật tiêu hao hết hạn sử dụng theo Điều 18.3 QĐ 686');
  const [disposeFinanceId, setDisposeFinanceId] = useState('');

  // Assign License Seat state
  const [assignAssetId, setAssignAssetId] = useState('');
  const [assignUserId, setAssignUserId] = useState('');

  // Create / Edit modals (null = closed, 'CREATE' or item = edit)
  const [consForm, setConsForm] = useState<ConsumableBatchItem | 'CREATE' | null>(null);
  const [consCode, setConsCode] = useState('');
  const [consName, setConsName] = useState('');
  const [consCatId, setConsCatId] = useState('');
  const [consUnitId, setConsUnitId] = useState('');
  const [consQty, setConsQty] = useState('50');
  const [consMeasure, setConsMeasure] = useState('Hộp');
  const [consExpiry, setConsExpiry] = useState('');
  const [consPrice, setConsPrice] = useState('150000');
  const [consOneTime, setConsOneTime] = useState(true);

  const [licForm, setLicForm] = useState<SoftwareLicenseItem | 'CREATE' | null>(null);
  const [licCode, setLicCode] = useState('');
  const [licName, setLicName] = useState('');
  const [licVendor, setLicVendor] = useState('');
  const [licKey, setLicKey] = useState('');
  const [licSeats, setLicSeats] = useState('20');
  const [licExpiry, setLicExpiry] = useState('');
  const [licCost, setLicCost] = useState('10000000');
  const [licUnitId, setLicUnitId] = useState('');

  const [quotaForm, setQuotaForm] = useState<QuotaStandard | 'CREATE' | null>(null);
  const [qCode, setQCode] = useState('');
  const [qName, setQName] = useState('');
  const [qCategory, setQCategory] = useState('GENERAL_EQUIPMENT');
  const [qAssetCatId, setQAssetCatId] = useState('');
  const [qMaxQty, setQMaxQty] = useState('10');
  const [qMaxPrice, setQMaxPrice] = useState('25000000');

  const [catForm, setCatForm] = useState<AssetCategory | 'CREATE' | null>(null);
  const [cCode, setCCode] = useState('');
  const [cName, setCName] = useState('');
  const [cClass, setCClass] = useState<AssetClass>('TANGIBLE');
  const [cBuilding, setCBuilding] = useState(false);
  const [cDepRate, setCDepRate] = useState('20');
  const [cLifeMonths, setCLifeMonths] = useState('60');

  const [modelForm, setModelForm] = useState<AssetModel | 'CREATE' | null>(null);
  const [mCode, setMCode] = useState('');
  const [mName, setMName] = useState('');
  const [mCatId, setMCatId] = useState('');
  const [mManufacturer, setMManufacturer] = useState('');
  const [mInterval, setMInterval] = useState('180');

  const loadData = async () => {
    try {
      const [cRes, lRes, qRes, catRes, modRes, uRes] = await Promise.all([
        api.get<ConsumableBatchItem[]>('/consumables'),
        api.get<SoftwareLicenseItem[]>('/licenses'),
        api.get<QuotaStandard[]>('/quotas'),
        api.get<AssetCategory[]>('/categories'),
        api.get<AssetModel[]>('/models'),
        api.get<OrganizationUnit[]>('/org-units'),
      ]);
      setConsumables(cRes.data);
      setLicenses(lRes.data);
      setQuotas(qRes.data);
      setCategories(catRes.data);
      setModels(modRes.data);
      setUnits(uRes.data);
      if (canDisposeExpired) {
        const finRes = await api.get<FinanceConfirmerOption[]>('/consumables/finance-confirmers');
        setFinanceUsers(finRes.data);
      }
      if (canUseOrAssign) {
        const [aRes, usrRes] = await Promise.all([
          api.get<AssetItem[]>('/assets'),
          api.get<AssignableUserItem[]>('/transfers/assignable-users'),
        ]);
        setAssets(aRes.data.filter((a) => !['LIQUIDATED', 'DESTROYED', 'WRITTEN_OFF'].includes(a.status)));
        setAssignableUsers(usrRes.data);
      }
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    Promise.all([
      api.get<ConsumableBatchItem[]>('/consumables'),
      api.get<SoftwareLicenseItem[]>('/licenses'),
      api.get<QuotaStandard[]>('/quotas'),
      api.get<AssetCategory[]>('/categories'),
      api.get<AssetModel[]>('/models'),
      api.get<OrganizationUnit[]>('/org-units'),
      canDisposeExpired
        ? api.get<FinanceConfirmerOption[]>('/consumables/finance-confirmers')
        : Promise.resolve({ data: [] as FinanceConfirmerOption[] }),
      canUseOrAssign
        ? api.get<AssetItem[]>('/assets')
        : Promise.resolve({ data: [] as AssetItem[] }),
      canUseOrAssign
        ? api.get<AssignableUserItem[]>('/transfers/assignable-users')
        : Promise.resolve({ data: [] as AssignableUserItem[] }),
    ])
      .then(([cRes, lRes, qRes, catRes, modRes, uRes, finRes, aRes, usrRes]) => {
        if (!active) return;
        setConsumables(cRes.data);
        setLicenses(lRes.data);
        setQuotas(qRes.data);
        setCategories(catRes.data);
        setModels(modRes.data);
        setUnits(uRes.data);
        if (canDisposeExpired) setFinanceUsers(finRes.data);
        if (canUseOrAssign) {
          setAssets(aRes.data.filter((a) => !['LIQUIDATED', 'DESTROYED', 'WRITTEN_OFF'].includes(a.status)));
          setAssignableUsers(usrRes.data);
        }
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, [canDisposeExpired, canUseOrAssign]);

  // --- Consumable handlers ---
  const openConsForm = (item: ConsumableBatchItem | 'CREATE') => {
    setConsForm(item);
    if (item === 'CREATE') {
      setConsCode('');
      setConsName('');
      setConsCatId(categories[0]?.id ?? '');
      setConsUnitId(units[0]?.id ?? '');
      setConsQty('50');
      setConsMeasure('Hộp');
      setConsExpiry('');
      setConsPrice('150000');
      setConsOneTime(true);
    } else {
      setConsCode(item.batchCode);
      setConsName(item.name);
      setConsCatId(item.categoryId);
      setConsUnitId(item.unitId);
      setConsQty(String(item.quantityOnHand));
      setConsMeasure(item.measureUnit);
      setConsExpiry(item.expiryDate ?? '');
      setConsPrice(String(item.unitPrice));
      setConsOneTime(item.isConsumedOnUse);
    }
  };

  const saveCons = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      if (consForm === 'CREATE') {
        await api.post('/consumables', {
          batchCode: consCode,
          name: consName,
          categoryId: consCatId,
          unitId: consUnitId,
          isConsumedOnUse: consOneTime,
          initialQuantity: Number(consQty),
          measureUnit: consMeasure,
          expiryDate: consExpiry || null,
          unitPrice: Number(consPrice),
        });
        setNotice(`Đã thêm lô vật tiêu hao ${consCode}.`);
      } else if (consForm) {
        await api.put(`/consumables/${consForm.id}`, {
          name: consName,
          categoryId: consCatId,
          unitId: consUnitId,
          isConsumedOnUse: consOneTime,
          measureUnit: consMeasure,
          expiryDate: consExpiry || null,
          unitPrice: Number(consPrice),
        });
        setNotice(`Đã cập nhật lô vật tiêu hao ${consForm.batchCode}.`);
      }
      setConsForm(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const deleteCons = async (c: ConsumableBatchItem) => {
    if (!window.confirm(`Xác nhận xóa lô vật tiêu hao ${c.batchCode} (${c.name})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/consumables/${c.id}`);
      setNotice(`Đã xóa lô ${c.batchCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleUse = async (b: ConsumableBatchItem) => {
    const qtyRaw = window.prompt(`Xuất dùng lô ${b.batchCode} (tồn: ${b.quantityOnHand} ${b.measureUnit}):`, '5');
    if (!qtyRaw) return;
    setError(null);
    try {
      await api.post(`/consumables/${b.id}/use`, { quantity: Number(qtyRaw), reason: 'Xuất sử dụng phục vụ giảng dạy/văn phòng' });
      setNotice(`Đã xuất dùng ${qtyRaw} ${b.measureUnit} từ lô ${b.batchCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openDisposeModal = (b: ConsumableBatchItem) => {
    if (financeUsers.length === 0) {
      setError('Không tìm thấy cán bộ Phòng Tài chính đang hoạt động để xác nhận hủy bỏ (BR-09).');
      return;
    }
    setDisposeBatch(b);
    setDisposeQty(String(b.quantityOnHand));
    setDisposeReason('Hủy bỏ vật tiêu hao hết hạn sử dụng theo Điều 18.3 QĐ 686');
    const first = financeUsers[0];
    setDisposeFinanceId(first ? (first.userId ?? first.id ?? '') : '');
  };

  const handleDisposeExpired = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!disposeBatch) return;
    if (!disposeFinanceId) {
      setError('Vui lòng chọn cán bộ Phòng Tài chính xác nhận hủy bỏ (BR-09).');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.post(`/consumables/${disposeBatch.id}/dispose-expired`, {
        quantity: Number(disposeQty),
        reason: disposeReason.trim(),
        financeConfirmerId: disposeFinanceId,
      });
      setNotice(`Đã lập biên bản hủy bỏ ${disposeQty} ${disposeBatch.measureUnit} có xác nhận Phòng Tài chính (BR-09).`);
      setDisposeBatch(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openConsumableDetail = async (id: string) => {
    setError(null);
    try {
      const { data } = await api.get<ConsumableBatchDetailResponse>(`/consumables/${id}`);
      setConsumableDetail(data);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openLicenseDetail = async (id: string) => {
    setError(null);
    try {
      const { data } = await api.get<SoftwareLicenseDetailResponse>(`/licenses/${id}`);
      setLicenseDetail(data);
      setAssignAssetId('');
      setAssignUserId('');
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleAssignLicenseSeat = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!licenseDetail) return;
    if (licenseDetail.license.assignedSeats >= licenseDetail.license.totalSeats) {
      setError(`Bản quyền ${licenseDetail.license.code} đã cấp đủ ${licenseDetail.license.totalSeats} ghế.`);
      return;
    }
    if (!assignAssetId && !assignUserId) {
      setError('Vui lòng chọn thiết bị hoặc cán bộ để cấp ghế bản quyền.');
      return;
    }
    setError(null);
    setNotice(null);
    try {
      await api.post(`/licenses/${licenseDetail.license.id}/assign`, {
        assetId: assignAssetId || null,
        userId: assignUserId || null,
      });
      const { data } = await api.get<SoftwareLicenseDetailResponse>(`/licenses/${licenseDetail.license.id}`);
      setLicenseDetail(data);
      setAssignAssetId('');
      setAssignUserId('');
      setNotice(`Đã cấp ghế bản quyền phần mềm ${licenseDetail.license.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleUnassignLicenseSeat = async (licenseId: string, assignmentId: string) => {
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/licenses/${licenseId}/assignments/${assignmentId}`);
      const { data } = await api.get<SoftwareLicenseDetailResponse>(`/licenses/${licenseId}`);
      setLicenseDetail(data);
      setNotice('Đã thu hồi ghế bản quyền.');
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  // --- License handlers ---
  const openLicForm = (item: SoftwareLicenseItem | 'CREATE') => {
    setLicForm(item);
    if (item === 'CREATE') {
      setLicCode('');
      setLicName('');
      setLicVendor('');
      setLicKey('');
      setLicSeats('20');
      setLicExpiry('');
      setLicCost('10000000');
      setLicUnitId(units[0]?.id ?? '');
    } else {
      setLicCode(item.code);
      setLicName(item.name);
      setLicVendor(item.vendor);
      setLicKey(item.licenseKeyMasked ?? '');
      setLicSeats(String(item.totalSeats));
      setLicExpiry(item.expiryDate ?? '');
      setLicCost(String(item.originalCost));
      setLicUnitId(item.managingUnitId);
    }
  };

  const saveLic = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      if (licForm === 'CREATE') {
        await api.post('/licenses', {
          code: licCode,
          name: licName,
          vendor: licVendor,
          licenseKeyMasked: licKey.trim() || null,
          totalSeats: Number(licSeats),
          expiryDate: licExpiry || null,
          originalCost: Number(licCost),
          managingUnitId: licUnitId,
        });
        setNotice(`Đã thêm bản quyền phần mềm ${licCode}.`);
      } else if (licForm) {
        await api.put(`/licenses/${licForm.id}`, {
          name: licName,
          vendor: licVendor,
          licenseKeyMasked: licKey.trim() || null,
          totalSeats: Number(licSeats),
          expiryDate: licExpiry || null,
          originalCost: Number(licCost),
          managingUnitId: licUnitId,
        });
        setNotice(`Đã cập nhật bản quyền phần mềm ${licForm.code}.`);
      }
      setLicForm(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const deleteLic = async (l: SoftwareLicenseItem) => {
    if (!window.confirm(`Xác nhận xóa bản quyền phần mềm ${l.code} (${l.name})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/licenses/${l.id}`);
      setNotice(`Đã xóa bản quyền ${l.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  // --- Quota handlers ---
  const openQuotaForm = (item: QuotaStandard | 'CREATE') => {
    setQuotaForm(item);
    if (item === 'CREATE') {
      setQCode('');
      setQName('');
      setQCategory('GENERAL_EQUIPMENT');
      setQAssetCatId(categories[0]?.id ?? '');
      setQMaxQty('10');
      setQMaxPrice('25000000');
    } else {
      setQCode(item.code);
      setQName(item.name);
      setQCategory(item.quotaCategory);
      setQAssetCatId(item.assetCategoryId);
      setQMaxQty(String(item.maxQuantityPerUnit));
      setQMaxPrice(String(item.maxUnitPrice));
    }
  };

  const saveQuota = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      if (quotaForm === 'CREATE') {
        await api.post('/quotas', {
          code: qCode,
          name: qName,
          quotaCategory: qCategory,
          assetCategoryId: qAssetCatId,
          maxQuantityPerUnit: Number(qMaxQty),
          maxUnitPrice: Number(qMaxPrice),
        });
        setNotice(`Đã thêm định mức ${qCode}.`);
      } else if (quotaForm) {
        await api.put(`/quotas/${quotaForm.id}`, {
          name: qName,
          quotaCategory: qCategory,
          assetCategoryId: qAssetCatId,
          maxQuantityPerUnit: Number(qMaxQty),
          maxUnitPrice: Number(qMaxPrice),
        });
        setNotice(`Đã cập nhật định mức ${quotaForm.code}.`);
      }
      setQuotaForm(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const deleteQuota = async (q: QuotaStandard) => {
    if (!window.confirm(`Xác nhận xóa định mức ${q.code} (${q.name})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/quotas/${q.id}`);
      setNotice(`Đã xóa định mức ${q.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  // --- Category handlers ---
  const openCatForm = (item: AssetCategory | 'CREATE') => {
    setCatForm(item);
    if (item === 'CREATE') {
      setCCode('');
      setCName('');
      setCClass('TANGIBLE');
      setCBuilding(false);
      setCDepRate('20');
      setCLifeMonths('60');
    } else {
      setCCode(item.code);
      setCName(item.name);
      setCClass(item.assetClass);
      setCBuilding(item.isBuildingOrFacility);
      setCDepRate(String(item.defaultDepreciationRate));
      setCLifeMonths(String(item.defaultUsefulLifeMonths));
    }
  };

  const saveCat = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      if (catForm === 'CREATE') {
        await api.post('/categories', {
          code: cCode,
          name: cName,
          assetClass: cClass,
          isBuildingOrFacility: cBuilding,
          defaultDepreciationRate: Number(cDepRate),
          defaultUsefulLifeMonths: Number(cLifeMonths),
          specSchemaJson: '{}',
        });
        setNotice(`Đã thêm danh mục ${cCode}.`);
      } else if (catForm) {
        await api.put(`/categories/${catForm.id}`, {
          name: cName,
          assetClass: cClass,
          isBuildingOrFacility: cBuilding,
          defaultDepreciationRate: Number(cDepRate),
          defaultUsefulLifeMonths: Number(cLifeMonths),
          specSchemaJson: null,
        });
        setNotice(`Đã cập nhật danh mục ${catForm.code}.`);
      }
      setCatForm(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const deleteCat = async (c: AssetCategory) => {
    if (!window.confirm(`Xác nhận xóa danh mục ${c.code} (${c.name})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/categories/${c.id}`);
      setNotice(`Đã xóa danh mục ${c.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  // --- Model handlers ---
  const openModelForm = (item: AssetModel | 'CREATE') => {
    setModelForm(item);
    if (item === 'CREATE') {
      setMCode('');
      setMName('');
      setMCatId(categories[0]?.id ?? '');
      setMManufacturer('');
      setMInterval('180');
    } else {
      setMCode(item.code);
      setMName(item.name);
      setMCatId(item.categoryId);
      setMManufacturer(item.manufacturer);
      setMInterval(item.maintenanceIntervalDays ? String(item.maintenanceIntervalDays) : '');
    }
  };

  const saveModel = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    setNotice(null);
    try {
      if (modelForm === 'CREATE') {
        await api.post('/models', {
          code: mCode,
          name: mName,
          categoryId: mCatId,
          manufacturer: mManufacturer,
          maintenanceIntervalDays: mInterval ? Number(mInterval) : null,
          defaultSpecsJson: '{}',
        });
        setNotice(`Đã thêm dòng thiết bị ${mCode}.`);
      } else if (modelForm) {
        await api.put(`/models/${modelForm.id}`, {
          name: mName,
          categoryId: mCatId,
          manufacturer: mManufacturer,
          maintenanceIntervalDays: mInterval ? Number(mInterval) : null,
          defaultSpecsJson: null,
        });
        setNotice(`Đã cập nhật dòng thiết bị ${modelForm.code}.`);
      }
      setModelForm(null);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const deleteModel = async (m: AssetModel) => {
    if (!window.confirm(`Xác nhận xóa dòng thiết bị ${m.code} (${m.name})?`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/models/${m.id}`);
      setNotice(`Đã xóa dòng thiết bị ${m.code}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-3">
        <div className="min-w-0">
          <h1 className="text-xl font-bold text-slate-900">Vật tiêu hao, Phần mềm, Định mức & Danh mục</h1>
          <p className="text-sm text-slate-500 mt-0.5">Điều 5 (Định mức) · Điều 7 (Danh mục & Dòng thiết bị, Phần mềm) · Điều 18 (Vật tiêu hao).</p>
        </div>
        <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
          <button onClick={() => setTab('consumables')} className={`px-3 py-1.5 text-xs font-semibold rounded-md flex items-center gap-1 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'consumables' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Boxes className="w-3.5 h-3.5 shrink-0" /> Vật tiêu hao ({consumables.length})
          </button>
          <button onClick={() => setTab('licenses')} className={`px-3 py-1.5 text-xs font-semibold rounded-md flex items-center gap-1 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'licenses' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <KeyRound className="w-3.5 h-3.5 shrink-0" /> Phần mềm ({licenses.length})
          </button>
          <button onClick={() => setTab('quotas')} className={`px-3 py-1.5 text-xs font-semibold rounded-md flex items-center gap-1 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'quotas' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Scale className="w-3.5 h-3.5 shrink-0" /> Định mức ({quotas.length})
          </button>
          <button onClick={() => setTab('categories')} className={`px-3 py-1.5 text-xs font-semibold rounded-md flex items-center gap-1 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'categories' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Tag className="w-3.5 h-3.5 shrink-0" /> Danh mục ({categories.length})
          </button>
          <button onClick={() => setTab('models')} className={`px-3 py-1.5 text-xs font-semibold rounded-md flex items-center gap-1 whitespace-nowrap shrink-0 cursor-pointer transition-colors ${tab === 'models' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}>
            <Layers className="w-3.5 h-3.5 shrink-0" /> Dòng thiết bị ({models.length})
          </button>
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {/* TAB 1: VẬT TIÊU HAO */}
      {tab === 'consumables' && (
        <div className="space-y-3">
          {isAdmin && (
            <div className="flex justify-end">
              <button onClick={() => openConsForm('CREATE')} className="px-3.5 py-2 bg-[#0B3D91] text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <Plus className="w-4 h-4" /> Nhập lô vật tiêu hao mới
              </button>
            </div>
          )}
          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã lô</th>
                  <th className="px-4 py-3">Tên vật tiêu hao</th>
                  <th className="px-4 py-3">Đơn vị</th>
                  <th className="px-4 py-3 text-right">Tồn kho</th>
                  <th className="px-4 py-3">Hạn dùng</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {consumables.map((c) => (
                  <tr key={c.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{c.batchCode}</td>
                    <td className="px-4 py-3 min-w-[220px]">
                      <div className="font-medium text-slate-900">{c.name}</div>
                      <div className="text-xs text-slate-400 mt-0.5">{c.isConsumedOnUse ? 'Mất đi sau 1 lần dùng' : 'Không mất đi khi dùng'}</div>
                    </td>
                    <td className="px-4 py-3 text-xs min-w-[160px] max-w-[240px]">{c.unitName}</td>
                    <td className="px-4 py-3 text-right font-mono font-bold whitespace-nowrap tabular-nums">{c.quantityOnHand} {c.measureUnit}</td>
                    <td className="px-4 py-3 text-xs whitespace-nowrap">
                      <div className="inline-flex items-center gap-1.5 whitespace-nowrap">
                        <span className="font-mono tabular-nums text-slate-700">{c.expiryDate ?? '—'}</span>
                        {c.isExpired && (
                          <span className="inline-flex items-center whitespace-nowrap shrink-0 px-2 py-0.5 text-[10px] font-bold bg-rose-100 text-rose-700 border border-rose-200 rounded-full">
                            HẾT HẠN
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => void openConsumableDetail(c.id)} title="Xem chi tiết & lịch sử xuất" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openConsForm(c)} title="Sửa lô" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void deleteCons(c)} title="Xóa lô" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
                          </>
                        )}
                        {canUseOrAssign && !c.isExpired && c.quantityOnHand > 0 && (
                          <button onClick={() => void handleUse(c)} className="px-2.5 py-1 text-xs font-semibold bg-blue-50 text-[#0B3D91] rounded-lg cursor-pointer">Xuất dùng</button>
                        )}
                        {canDisposeExpired && c.isExpired && c.quantityOnHand > 0 && (
                          <button onClick={() => openDisposeModal(c)} className="px-2.5 py-1 text-xs font-semibold bg-rose-600 text-white rounded-lg cursor-pointer">Hủy bỏ (BR-09)</button>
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

      {/* TAB 2: PHẦN MỀM */}
      {tab === 'licenses' && (
        <div className="space-y-3">
          {isAdmin && (
            <div className="flex justify-end">
              <button onClick={() => openLicForm('CREATE')} className="px-3.5 py-2 bg-[#0B3D91] text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <Plus className="w-4 h-4" /> Thêm bản quyền phần mềm
              </button>
            </div>
          )}
          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã PM</th>
                  <th className="px-4 py-3">Tên Phần mềm & Hãng</th>
                  <th className="px-4 py-3">Mã bản quyền</th>
                  <th className="px-4 py-3 text-right">Ghế đã cấp</th>
                  <th className="px-4 py-3">Hết hạn</th>
                  <th className="px-4 py-3 text-right">Nguyên giá</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {licenses.map((l) => (
                  <tr key={l.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{l.code}</td>
                    <td className="px-4 py-3 min-w-[220px]">
                      <div className="font-medium text-slate-900">{l.name}</div>
                      <div className="text-xs text-slate-500 mt-0.5">{l.vendor} · {l.managingUnitName}</div>
                    </td>
                    <td className="px-4 py-3 font-mono text-xs text-slate-600 whitespace-nowrap">{l.licenseKeyMasked ?? '—'}</td>
                    <td className="px-4 py-3 text-right font-mono font-semibold whitespace-nowrap tabular-nums">{l.assignedSeats} / {l.totalSeats}</td>
                    <td className="px-4 py-3 text-xs font-mono whitespace-nowrap tabular-nums">{l.expiryDate ?? 'Vĩnh viễn'}</td>
                    <td className="px-4 py-3 text-right font-mono whitespace-nowrap tabular-nums">{fmtVnd(l.originalCost)}</td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => void openLicenseDetail(l.id)} title="Xem chi tiết & ghế đã cấp" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openLicForm(l)} title="Sửa bản quyền" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void deleteLic(l)} title="Xóa bản quyền" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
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

      {/* TAB 3: ĐỊNH MỨC */}
      {tab === 'quotas' && (
        <div className="space-y-3">
          {isAdmin && (
            <div className="flex justify-end">
              <button onClick={() => openQuotaForm('CREATE')} className="px-3.5 py-2 bg-[#0B3D91] text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <Plus className="w-4 h-4" /> Thêm tiêu chuẩn định mức
              </button>
            </div>
          )}
          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã định mức</th>
                  <th className="px-4 py-3">Tên tiêu chuẩn định mức (Điều 5)</th>
                  <th className="px-4 py-3">Phân nhóm</th>
                  <th className="px-4 py-3 text-right">SL tối đa / ĐV</th>
                  <th className="px-4 py-3 text-right">Đơn giá trần</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {quotas.map((q) => (
                  <tr key={q.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{q.code}</td>
                    <td className="px-4 py-3 min-w-[220px]">
                      <div className="font-medium text-slate-900">{q.name}</div>
                      <div className="text-xs text-slate-500 mt-0.5">Danh mục: {q.assetCategoryName}</div>
                    </td>
                    <td className="px-4 py-3 text-xs whitespace-nowrap">{viEnum(q.quotaCategory, QUOTA_CATEGORY_VI)}</td>
                    <td className="px-4 py-3 text-right font-bold whitespace-nowrap tabular-nums">{q.maxQuantityPerUnit}</td>
                    <td className="px-4 py-3 text-right font-mono whitespace-nowrap tabular-nums">{fmtVnd(q.maxUnitPrice)}</td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setQuotaDetail(q)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openQuotaForm(q)} title="Sửa định mức" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void deleteQuota(q)} title="Xóa định mức" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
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

      {/* TAB 4: DANH MỤC TÀI SẢN */}
      {tab === 'categories' && (
        <div className="space-y-3">
          {isAdmin && (
            <div className="flex justify-end">
              <button onClick={() => openCatForm('CREATE')} className="px-3.5 py-2 bg-[#0B3D91] text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <Plus className="w-4 h-4" /> Thêm danh mục tài sản
              </button>
            </div>
          )}
          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã danh mục</th>
                  <th className="px-4 py-3">Tên danh mục</th>
                  <th className="px-4 py-3">Phân loại (Điều 7)</th>
                  <th className="px-4 py-3 text-right">Tỷ lệ khấu hao</th>
                  <th className="px-4 py-3 text-right">Thời hạn SD</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {categories.map((c) => (
                  <tr key={c.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{c.code}</td>
                    <td className="px-4 py-3 font-medium min-w-[220px]">
                      <div className="inline-flex items-center gap-1.5 flex-wrap">
                        <span>{c.name}</span>
                        {c.isBuildingOrFacility && (
                          <span className="inline-flex items-center whitespace-nowrap shrink-0 px-2 py-0.5 text-[10px] font-bold bg-purple-100 text-purple-700 border border-purple-200 rounded-full">
                            Nhà/Công trình
                          </span>
                        )}
                      </div>
                    </td>
                    <td className="px-4 py-3 text-xs whitespace-nowrap">{viEnum(c.assetClass, ASSET_CLASS_VI)}</td>
                    <td className="px-4 py-3 text-right font-mono whitespace-nowrap tabular-nums">{c.defaultDepreciationRate}% / năm</td>
                    <td className="px-4 py-3 text-right text-xs whitespace-nowrap tabular-nums">{c.defaultUsefulLifeMonths} tháng</td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setCatDetail(c)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openCatForm(c)} title="Sửa danh mục" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void deleteCat(c)} title="Xóa danh mục" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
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

      {/* TAB 5: DÒNG THIẾT BỊ / MODEL */}
      {tab === 'models' && (
        <div className="space-y-3">
          {isAdmin && (
            <div className="flex justify-end">
              <button onClick={() => openModelForm('CREATE')} className="px-3.5 py-2 bg-[#0B3D91] text-white text-xs font-semibold rounded-lg inline-flex items-center gap-1.5 cursor-pointer">
                <Plus className="w-4 h-4" /> Thêm dòng thiết bị (Model)
              </button>
            </div>
          )}
          <div className="bg-white rounded-xl border border-slate-200 overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-4 py-3">Mã dòng TB</th>
                  <th className="px-4 py-3">Tên dòng thiết bị</th>
                  <th className="px-4 py-3">Danh mục</th>
                  <th className="px-4 py-3">Hãng sản xuất</th>
                  <th className="px-4 py-3 text-right">Chu kỳ bảo trì</th>
                  <th className="px-4 py-3 text-right">Thao tác</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {models.map((m) => (
                  <tr key={m.id} className="hover:bg-slate-50/70 transition-colors">
                    <td className="px-4 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{m.code}</td>
                    <td className="px-4 py-3 font-medium min-w-[220px]">{m.name}</td>
                    <td className="px-4 py-3 text-xs text-slate-600 whitespace-nowrap">{m.categoryName}</td>
                    <td className="px-4 py-3 text-xs whitespace-nowrap">{m.manufacturer}</td>
                    <td className="px-4 py-3 text-right text-xs whitespace-nowrap tabular-nums">{m.maintenanceIntervalDays ? `${m.maintenanceIntervalDays} ngày` : '—'}</td>
                    <td className="px-4 py-3 text-right whitespace-nowrap">
                      <div className="inline-flex items-center gap-1">
                        <button onClick={() => setModelDetail(m)} title="Xem chi tiết" className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"><Eye className="w-4 h-4" /></button>
                        {isAdmin && (
                          <>
                            <button onClick={() => openModelForm(m)} title="Sửa dòng thiết bị" className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"><Pencil className="w-4 h-4" /></button>
                            <button onClick={() => void deleteModel(m)} title="Xóa dòng thiết bị" className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"><Trash2 className="w-4 h-4" /></button>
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

      {/* DETAIL MODALS */}
      {consumableDetail && (
        <Modal title={`Chi tiết lô vật tiêu hao: ${consumableDetail.batch.batchCode}`} subtitle={consumableDetail.batch.name} onClose={() => setConsumableDetail(null)} maxWidthClass="max-w-2xl">
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-3.5 rounded-lg">
            <div><span className="text-slate-500">Đơn vị quản lý:</span> <strong>{consumableDetail.batch.unitName}</strong></div>
            <div><span className="text-slate-500">Tồn kho hiện tại:</span> <strong>{consumableDetail.batch.quantityOnHand} {consumableDetail.batch.measureUnit}</strong></div>
            <div><span className="text-slate-500">Đơn giá:</span> <strong>{fmtVnd(consumableDetail.batch.unitPrice)}</strong></div>
            <div><span className="text-slate-500">Hạn sử dụng:</span> <strong>{consumableDetail.batch.expiryDate ?? 'Không giới hạn'}</strong></div>
          </div>
          <div>
            <div className="text-xs font-bold text-slate-700 mb-1.5">Lịch sử nhập / xuất / hủy ({consumableDetail.transactions.length})</div>
            <div className="border rounded-lg overflow-hidden">
              <table className="w-full text-xs text-left">
                <thead className="bg-slate-50 text-slate-500">
                  <tr><th className="px-3 py-2">Thời gian</th><th className="px-3 py-2">Loại GD</th><th className="px-3 py-2 text-right">Biến động</th><th className="px-3 py-2">Người thực hiện & Lý do</th></tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {consumableDetail.transactions.map((t) => (
                    <tr key={t.id}>
                      <td className="px-3 py-2">{new Date(t.createdAt).toLocaleString('vi-VN')}</td>
                      <td className="px-3 py-2 font-semibold">{TX_TYPE_VI[t.txType] ?? t.txType}</td>
                      <td className={`px-3 py-2 text-right font-mono font-bold ${t.quantityDelta >= 0 ? 'text-emerald-700' : 'text-rose-700'}`}>{t.quantityDelta > 0 ? `+${t.quantityDelta}` : t.quantityDelta}</td>
                      <td className="px-3 py-2">{t.actorName} — {t.reason}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </div>
        </Modal>
      )}

      {licenseDetail && (
        <Modal title={`Chi tiết bản quyền: ${licenseDetail.license.code}`} subtitle={`${licenseDetail.license.name} — ${licenseDetail.license.vendor}`} onClose={() => setLicenseDetail(null)} maxWidthClass="max-w-2xl">
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-3.5 rounded-lg">
            <div><span className="text-slate-500">Mã bản quyền:</span> <strong className="font-mono">{licenseDetail.license.licenseKeyMasked ?? '—'}</strong></div>
            <div><span className="text-slate-500">Số ghế đã cấp:</span> <strong>{licenseDetail.license.assignedSeats} / {licenseDetail.license.totalSeats}</strong></div>
            <div><span className="text-slate-500">Đơn vị quản lý:</span> <strong>{licenseDetail.license.managingUnitName}</strong></div>
            <div><span className="text-slate-500">Nguyên giá:</span> <strong>{fmtVnd(licenseDetail.license.originalCost)}</strong></div>
          </div>
          <div>
            <div className="text-xs font-bold text-slate-700 mb-1.5">Danh sách cấp ghế ({licenseDetail.assignments.length})</div>
            {licenseDetail.assignments.length === 0 ? (
              <p className="text-xs text-slate-400 italic">Chưa cấp phát ghế nào.</p>
            ) : (
              <div className="space-y-1.5">
                {licenseDetail.assignments.map((a) => (
                  <div key={a.id} className="flex items-center justify-between text-xs p-2.5 bg-slate-50 rounded-lg border">
                    <div>
                      {a.assetCode ? <span className="font-mono font-semibold text-[#0B3D91]">{a.assetCode} ({a.assetName})</span> : null}
                      {a.userName ? <span className="ml-2 font-medium">{a.userName}</span> : null}
                    </div>
                    {canUseOrAssign && (
                      <button
                        onClick={() => void handleUnassignLicenseSeat(licenseDetail.license.id, a.id)}
                        className="text-rose-600 hover:underline font-semibold cursor-pointer"
                      >
                        Thu hồi ghế
                      </button>
                    )}
                  </div>
                ))}
              </div>
            )}
          </div>
          {canUseOrAssign && (
            <form onSubmit={handleAssignLicenseSeat} className="pt-3 border-t border-slate-200 space-y-2.5">
              <div className="flex items-center justify-between text-xs">
                <span className="font-bold text-slate-700">Cấp ghế bản quyền mới</span>
                <span className="text-slate-500 tabular-nums">
                  Còn trống: {Math.max(0, licenseDetail.license.totalSeats - licenseDetail.license.assignedSeats)} / {licenseDetail.license.totalSeats} ghế
                </span>
              </div>
              {licenseDetail.license.assignedSeats >= licenseDetail.license.totalSeats ? (
                <div className="text-xs text-amber-700 bg-amber-50 border border-amber-200 rounded-lg p-2.5">
                  Đã cấp hết toàn bộ số ghế bản quyền. Vui lòng thu hồi ghế trước khi cấp mới.
                </div>
              ) : (
                <div className="grid grid-cols-1 sm:grid-cols-5 gap-2">
                  <select
                    value={assignAssetId}
                    onChange={(e) => setAssignAssetId(e.target.value)}
                    className="sm:col-span-2 px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
                  >
                    <option value="">-- Chọn thiết bị (tùy chọn) --</option>
                    {assets.map((asset) => (
                      <option key={asset.id} value={asset.id}>
                        {asset.assetCode} — {asset.name}
                      </option>
                    ))}
                  </select>
                  <select
                    value={assignUserId}
                    onChange={(e) => setAssignUserId(e.target.value)}
                    className="sm:col-span-2 px-2.5 py-1.5 text-xs border border-slate-300 rounded-lg bg-white"
                  >
                    <option value="">-- Chọn cán bộ (tùy chọn) --</option>
                    {assignableUsers.map((u) => (
                      <option key={u.userId} value={u.userId}>
                        {u.employeeCode} — {u.fullName} ({u.unitName})
                      </option>
                    ))}
                  </select>
                  <button
                    type="submit"
                    className="px-3 py-1.5 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer whitespace-nowrap"
                  >
                    + Cấp ghế
                  </button>
                </div>
              )}
            </form>
          )}
        </Modal>
      )}

      {quotaDetail && (
        <Modal title={`Chi tiết định mức: ${quotaDetail.code}`} subtitle={quotaDetail.name} onClose={() => setQuotaDetail(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Phân nhóm:</span><div className="font-semibold mt-0.5">{viEnum(quotaDetail.quotaCategory, QUOTA_CATEGORY_VI)}</div></div>
            <div><span className="text-slate-500">Danh mục TS:</span><div className="font-semibold mt-0.5">{quotaDetail.assetCategoryName}</div></div>
            <div><span className="text-slate-500">SL tối đa / đơn vị:</span><div className="font-bold text-[#0B3D91] mt-0.5">{quotaDetail.maxQuantityPerUnit}</div></div>
            <div><span className="text-slate-500">Đơn giá trần:</span><div className="font-mono font-bold mt-0.5">{fmtVnd(quotaDetail.maxUnitPrice)}</div></div>
          </div>
        </Modal>
      )}

      {catDetail && (
        <Modal title={`Chi tiết danh mục: ${catDetail.code}`} subtitle={catDetail.name} onClose={() => setCatDetail(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Nhóm tài sản:</span><div className="font-semibold mt-0.5">{viEnum(catDetail.assetClass, ASSET_CLASS_VI)}</div></div>
            <div><span className="text-slate-500">Nhà/Công trình (BR-06):</span><div className="font-semibold mt-0.5">{catDetail.isBuildingOrFacility ? 'Có' : 'Không'}</div></div>
            <div><span className="text-slate-500">Tỷ lệ khấu hao mặc định:</span><div className="font-mono font-bold mt-0.5">{catDetail.defaultDepreciationRate}% / năm</div></div>
            <div><span className="text-slate-500">Thời gian sử dụng:</span><div className="font-semibold mt-0.5">{catDetail.defaultUsefulLifeMonths} tháng</div></div>
          </div>
        </Modal>
      )}

      {modelDetail && (
        <Modal title={`Chi tiết dòng thiết bị: ${modelDetail.code}`} subtitle={modelDetail.name} onClose={() => setModelDetail(null)}>
          <div className="grid grid-cols-2 gap-3 text-xs bg-slate-50 p-4 rounded-lg">
            <div><span className="text-slate-500">Danh mục:</span><div className="font-semibold mt-0.5">{modelDetail.categoryName}</div></div>
            <div><span className="text-slate-500">Hãng sản xuất:</span><div className="font-semibold mt-0.5">{modelDetail.manufacturer}</div></div>
            <div><span className="text-slate-500">Chu kỳ bảo trì OEM:</span><div className="font-semibold mt-0.5">{modelDetail.maintenanceIntervalDays ? `${modelDetail.maintenanceIntervalDays} ngày` : 'Không quy định'}</div></div>
            <div><span className="text-slate-500">Phân loại:</span><div className="font-semibold mt-0.5">{viEnum(modelDetail.assetClass, ASSET_CLASS_VI)}</div></div>
          </div>
        </Modal>
      )}

      {/* FORM MODALS: CREATE / EDIT */}
      {consForm && (
        <Modal title={consForm === 'CREATE' ? 'Nhập lô vật tiêu hao mới' : `Sửa lô: ${consForm.batchCode}`} onClose={() => setConsForm(null)}>
          <form onSubmit={saveCons} className="space-y-3 text-sm">
            {consForm === 'CREATE' && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Mã lô *</label>
                <input required value={consCode} onChange={(e) => setConsCode(e.target.value)} placeholder="VD: VTH-2026-01" className="w-full px-3 py-2 border rounded-lg" />
              </div>
            )}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên vật tiêu hao *</label>
              <input required value={consName} onChange={(e) => setConsName(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Danh mục</label>
                <select value={consCatId} onChange={(e) => setConsCatId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị quản lý</label>
                <select value={consUnitId} onChange={(e) => setConsUnitId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
                </select>
              </div>
            </div>
            <div className="grid grid-cols-3 gap-3">
              {consForm === 'CREATE' && (
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Số lượng nhập *</label>
                  <input type="number" min={0} required value={consQty} onChange={(e) => setConsQty(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
                </div>
              )}
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị tính *</label>
                <input required value={consMeasure} onChange={(e) => setConsMeasure(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn giá (VNĐ)</label>
                <input type="number" min={0} value={consPrice} onChange={(e) => setConsPrice(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Hạn sử dụng</label>
              <input type="date" value={consExpiry} onChange={(e) => setConsExpiry(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <label className="flex items-center gap-2 text-xs cursor-pointer">
              <input type="checkbox" checked={consOneTime} onChange={(e) => setConsOneTime(e.target.checked)} /> Mất đi sau 1 lần sử dụng (hóa chất, mực in, giấy...)
            </label>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setConsForm(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu</button>
            </div>
          </form>
        </Modal>
      )}

      {licForm && (
        <Modal title={licForm === 'CREATE' ? 'Thêm bản quyền phần mềm' : `Sửa bản quyền: ${licForm.code}`} onClose={() => setLicForm(null)}>
          <form onSubmit={saveLic} className="space-y-3 text-sm">
            {licForm === 'CREATE' && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Mã phần mềm *</label>
                <input required value={licCode} onChange={(e) => setLicCode(e.target.value)} placeholder="VD: SW-MATLAB-2026" className="w-full px-3 py-2 border rounded-lg" />
              </div>
            )}
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Tên phần mềm *</label>
                <input required value={licName} onChange={(e) => setLicName(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Hãng / Nhà cung cấp *</label>
                <input required value={licVendor} onChange={(e) => setLicVendor(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Tổng số ghế *</label>
                <input type="number" min={1} required value={licSeats} onChange={(e) => setLicSeats(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Nguyên giá (VNĐ)</label>
                <input type="number" min={0} value={licCost} onChange={(e) => setLicCost(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày hết hạn</label>
                <input type="date" value={licExpiry} onChange={(e) => setLicExpiry(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">License Key (che một phần)</label>
                <input value={licKey} onChange={(e) => setLicKey(e.target.value)} placeholder="XXXX-XXXX-1234" className="w-full px-3 py-2 border rounded-lg font-mono text-xs" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị quản lý</label>
                <select value={licUnitId} onChange={(e) => setLicUnitId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
                </select>
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setLicForm(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu</button>
            </div>
          </form>
        </Modal>
      )}

      {quotaForm && (
        <Modal title={quotaForm === 'CREATE' ? 'Thêm tiêu chuẩn định mức (Điều 5)' : `Sửa định mức: ${quotaForm.code}`} onClose={() => setQuotaForm(null)}>
          <form onSubmit={saveQuota} className="space-y-3 text-sm">
            {quotaForm === 'CREATE' && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Mã định mức *</label>
                <input required value={qCode} onChange={(e) => setQCode(e.target.value)} placeholder="VD: DM-PC-VP" className="w-full px-3 py-2 border rounded-lg" />
              </div>
            )}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên tiêu chuẩn định mức *</label>
              <input required value={qName} onChange={(e) => setQName(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Phân nhóm (Điều 5)</label>
                <select value={qCategory} onChange={(e) => setQCategory(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  <option value="GENERAL_EQUIPMENT">Máy móc, thiết bị phổ biến</option>
                  <option value="EDU_SPECIALIZED_EQUIPMENT">Thiết bị chuyên dùng giáo dục & ĐT</option>
                  <option value="VEHICLE">Xe ô tô & Phương tiện vận tải</option>
                  <option value="NTU_CUSTOM">Định mức đặc thù ĐH Nha Trang</option>
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Danh mục tài sản</label>
                <select value={qAssetCatId} onChange={(e) => setQAssetCatId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Số lượng tối đa / đơn vị *</label>
                <input type="number" min={1} required value={qMaxQty} onChange={(e) => setQMaxQty(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn giá trần (VNĐ) *</label>
                <input type="number" min={0} required value={qMaxPrice} onChange={(e) => setQMaxPrice(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setQuotaForm(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu</button>
            </div>
          </form>
        </Modal>
      )}

      {catForm && (
        <Modal title={catForm === 'CREATE' ? 'Thêm danh mục tài sản' : `Sửa danh mục: ${catForm.code}`} onClose={() => setCatForm(null)}>
          <form onSubmit={saveCat} className="space-y-3 text-sm">
            {catForm === 'CREATE' && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Mã danh mục *</label>
                <input required value={cCode} onChange={(e) => setCCode(e.target.value)} placeholder="VD: CAT_AUDIO" className="w-full px-3 py-2 border rounded-lg" />
              </div>
            )}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên danh mục *</label>
              <input required value={cName} onChange={(e) => setCName(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Phân loại</label>
                <select value={cClass} onChange={(e) => setCClass(e.target.value as AssetClass)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  <option value="TANGIBLE">Tài sản hữu hình</option>
                  <option value="INTANGIBLE">Tài sản vô hình</option>
                  <option value="CONSUMABLE">Vật tiêu hao</option>
                  <option value="NATURAL_RESOURCE">Tài nguyên</option>
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Khấu hao (%/năm)</label>
                <input type="number" step="0.1" min={0} value={cDepRate} onChange={(e) => setCDepRate(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Thời hạn (tháng)</label>
                <input type="number" min={0} value={cLifeMonths} onChange={(e) => setCLifeMonths(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <label className="flex items-center gap-2 text-xs cursor-pointer">
              <input type="checkbox" checked={cBuilding} onChange={(e) => setCBuilding(e.target.checked)} /> Là nhà làm việc / công trình sự nghiệp (áp dụng ngưỡng 500 triệu Bộ GD&ĐT — BR-06)
            </label>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setCatForm(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu</button>
            </div>
          </form>
        </Modal>
      )}

      {modelForm && (
        <Modal title={modelForm === 'CREATE' ? 'Thêm dòng thiết bị (Model)' : `Sửa dòng thiết bị: ${modelForm.code}`} onClose={() => setModelForm(null)}>
          <form onSubmit={saveModel} className="space-y-3 text-sm">
            {modelForm === 'CREATE' && (
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Mã dòng thiết bị *</label>
                <input required value={mCode} onChange={(e) => setMCode(e.target.value)} placeholder="VD: MOD-EPSON-EBX" className="w-full px-3 py-2 border rounded-lg" />
              </div>
            )}
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên dòng thiết bị *</label>
              <input required value={mName} onChange={(e) => setMName(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
            </div>
            <div className="grid grid-cols-3 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Danh mục</label>
                <select value={mCatId} onChange={(e) => setMCatId(e.target.value)} className="w-full px-3 py-2 border rounded-lg bg-white">
                  {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Hãng sản xuất *</label>
                <input required value={mManufacturer} onChange={(e) => setMManufacturer(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Chu kỳ bảo trì (ngày)</label>
                <input type="number" min={0} value={mInterval} onChange={(e) => setMInterval(e.target.value)} className="w-full px-3 py-2 border rounded-lg" />
              </div>
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setModelForm(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Lưu</button>
            </div>
          </form>
        </Modal>
      )}

      {disposeBatch && (
        <Modal
          title={`Xác nhận hủy bỏ vật tiêu hao hết hạn (BR-09): ${disposeBatch.batchCode}`}
          subtitle={`${disposeBatch.name} · Tồn kho hiện tại: ${disposeBatch.quantityOnHand} ${disposeBatch.measureUnit}`}
          onClose={() => setDisposeBatch(null)}
        >
          <form onSubmit={handleDisposeExpired} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Cán bộ Phòng Tài chính xác nhận (Điều 18.3) *</label>
              <select
                required
                value={disposeFinanceId}
                onChange={(e) => setDisposeFinanceId(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white"
              >
                <option value="">-- Chọn cán bộ Phòng Tài chính --</option>
                {financeUsers.map((fu) => {
                  const fid = fu.userId ?? fu.id ?? '';
                  return (
                    <option key={fid} value={fid}>
                      {fu.employeeCode} — {fu.fullName} ({fu.unitName})
                    </option>
                  );
                })}
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Số lượng hủy bỏ ({disposeBatch.measureUnit}) *</label>
              <input
                type="number"
                min={1}
                max={disposeBatch.quantityOnHand}
                required
                value={disposeQty}
                onChange={(e) => setDisposeQty(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Lý do hủy bỏ *</label>
              <textarea
                required
                rows={2}
                value={disposeReason}
                onChange={(e) => setDisposeReason(e.target.value)}
                className="w-full px-3 py-2 border border-slate-300 rounded-lg"
              />
            </div>
            <div className="flex justify-end gap-2 pt-3 border-t">
              <button type="button" onClick={() => setDisposeBatch(null)} className="px-4 py-2 text-xs font-semibold bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold bg-rose-600 hover:bg-rose-700 text-white rounded-lg cursor-pointer">Xác nhận hủy bỏ</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
