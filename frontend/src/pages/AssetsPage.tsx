import React, { useCallback, useEffect, useRef, useState } from 'react';
import { Link } from 'react-router-dom';
import QRCode from 'qrcode';
import {
  ArrowUpRight,
  Download,
  Eye,
  FileSpreadsheet,
  FileText,
  PackagePlus,
  Pencil,
  Plus,
  QrCode,
  RotateCcw,
  Scale,
  Search,
  ShieldAlert,
  Trash2,
  Upload,
  X,
} from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import { DOC_TYPE_VI, REVAL_REASON_VI, viEnum } from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { Modal } from '../components/DetailModal';
import {
  ASSET_STATUS_LABELS,
  FUNDING_LABELS,
  type AssetBatchSummaryItem,
  type AssetCategory,
  type AssetDetailResponse,
  type AssetItem,
  type AssetModel,
  type AssetStatus,
  type AssignableUserItem,
  type BulkImportAssetsResult,
  type CreateAssetBatchResult,
  type FundingSource,
  type LocationItem,
  type OrganizationUnit,
  type PagedAssetsResponse,
  type UsagePurpose,
} from '../types/api';

const fmtVnd = (n: number) => `${new Intl.NumberFormat('vi-VN').format(n)} ₫`;

export function AssetsPage() {
  const { hasRole } = useAuth();
  const isAdmin = hasRole('INFRA_IT_ADMIN');
  const canRevalue = hasRole('FINANCE_STAFF', 'INFRA_IT_ADMIN', 'RECTOR');
  const canReclaim = hasRole('INFRA_IT_ADMIN', 'RECTOR');
  const canManageDocuments = hasRole('INFRA_IT_ADMIN', 'UNIT_MANAGER', 'FINANCE_STAFF', 'RECTOR', 'ASSET_TECHNICIAN');

  const [viewMode, setViewMode] = useState<'batch' | 'code'>('code');
  const [assets, setAssets] = useState<AssetItem[]>([]);
  const [batches, setBatches] = useState<AssetBatchSummaryItem[]>([]);
  const [models, setModels] = useState<AssetModel[]>([]);
  const [categories, setCategories] = useState<AssetCategory[]>([]);
  const [units, setUnits] = useState<OrganizationUnit[]>([]);
  const [locations, setLocations] = useState<LocationItem[]>([]);
  const [assignableUsers, setAssignableUsers] = useState<AssignableUserItem[]>([]);
  const [availableVouchers, setAvailableVouchers] = useState<string[]>([]);
  const [availableYears, setAvailableYears] = useState<number[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [totalPages, setTotalPages] = useState(1);

  // NTU standard filters (qlts.ntu.edu.vn)
  const [search, setSearch] = useState('');
  const [filterBatchCode, setFilterBatchCode] = useState('');
  const [filterVoucher, setFilterVoucher] = useState('');
  const [filterYear, setFilterYear] = useState('');
  const [filterUnit, setFilterUnit] = useState('');
  const [filterLocation, setFilterLocation] = useState('');
  const [filterAssetClass, setFilterAssetClass] = useState('');
  const [filterCategory, setFilterCategory] = useState('');
  const [filterStatus, setFilterStatus] = useState('');
  const [onlyMyCustody, setOnlyMyCustody] = useState(false);
  const [sortBy, setSortBy] = useState('name');
  const [sortDir, setSortDir] = useState<'asc' | 'desc'>('asc');
  const [page, setPage] = useState(1);
  const [pageSize, setPageSize] = useState(30);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  // Create modal (single OR batch .01..N)
  const [showCreate, setShowCreate] = useState(false);
  const [code, setCode] = useState('');
  const [batchQty, setBatchQty] = useState('1');
  const [voucherNo, setVoucherNo] = useState('KHTC');
  const [purchaseYear, setPurchaseYear] = useState(() => String(new Date().getFullYear()));
  const [name, setName] = useState('');
  const [modelId, setModelId] = useState('');
  const [funding, setFunding] = useState<FundingSource>('INVESTMENT_PURCHASE');
  const [purpose, setPurpose] = useState<UsagePurpose>('DIRECT_MISSION');
  const [originalCost, setOriginalCost] = useState('25000000');
  const [isSecret, setIsSecret] = useState(false);
  const [specsJson, setSpecsJson] = useState('{"serial":"","note":""}');

  // Quick-add AssetModel inline inside Create Asset modal
  const [showQuickModel, setShowQuickModel] = useState(false);
  const [qmCode, setQmCode] = useState('');
  const [qmName, setQmName] = useState('');
  const [qmCatId, setQmCatId] = useState('');
  const [qmManufacturer, setQmManufacturer] = useState('');
  const [qmInterval, setQmInterval] = useState('180');
  const [qmSaving, setQmSaving] = useState(false);

  // Detail + QR + Revalue + Document modal
  const [detail, setDetail] = useState<AssetDetailResponse | null>(null);
  const [qrDataUrl, setQrDataUrl] = useState<string>('');
  const [revalCost, setRevalCost] = useState('');
  const [revalDecision, setRevalDecision] = useState('');
  const [revalReason, setRevalReason] = useState('UPGRADE_EXPANSION');
  const [docFileName, setDocFileName] = useState('');
  const [docArchiveUnitId, setDocArchiveUnitId] = useState('');

  // Allocate modal (WF-02)
  const [allocAsset, setAllocAsset] = useState<AssetItem | null>(null);
  const [allocUnitId, setAllocUnitId] = useState('');
  const [allocLocId, setAllocLocId] = useState('');
  const [allocOperatorId, setAllocOperatorId] = useState('');
  const [allocDocRef, setAllocDocRef] = useState('BBBG-2026-01');
  const [allocQuotaReason, setAllocQuotaReason] = useState('');

  // Bulk import modal (WF-10)
  const [showImport, setShowImport] = useState(false);
  const [importFile, setImportFile] = useState<File | null>(null);
  const [importResult, setImportResult] = useState<BulkImportAssetsResult | null>(null);

  // Edit asset modal
  const [editAsset, setEditAsset] = useState<AssetItem | null>(null);
  const [editName, setEditName] = useState('');
  const [editPurpose, setEditPurpose] = useState<UsagePurpose>('DIRECT_MISSION');
  const [editOperatorId, setEditOperatorId] = useState('');
  const [editInsNo, setEditInsNo] = useState('');
  const [editInsExpiry, setEditInsExpiry] = useState('');
  const [editSecret, setEditSecret] = useState(false);
  const [editSpecs, setEditSpecs] = useState('{}');

  const searchRef = useRef(search);

  const buildFilterParams = useCallback(
    (targetPage = page, overrideBatch?: string, searchText = searchRef.current) => {
      const params: Record<string, string | number | boolean> = {
        page: targetPage,
        pageSize,
        sortBy,
        sortDir,
      };
      if (searchText.trim()) params.search = searchText.trim();
      const effectiveBatch = overrideBatch !== undefined ? overrideBatch : filterBatchCode.trim();
      if (effectiveBatch) params.batchCode = effectiveBatch;
      if (filterVoucher) params.receiptVoucherNo = filterVoucher;
      if (filterYear) params.purchaseYear = Number(filterYear);
      if (filterUnit) params.unitId = filterUnit;
      if (filterLocation) params.locationId = filterLocation;
      if (filterAssetClass) params.assetClass = filterAssetClass;
      if (filterCategory) params.categoryId = filterCategory;
      if (filterStatus) params.status = filterStatus;
      if (onlyMyCustody) params.onlyMyCustody = true;
      return params;
    },
    [page, pageSize, sortBy, sortDir, filterStatus, filterUnit, filterVoucher, filterYear, filterLocation, filterAssetClass, filterCategory, filterBatchCode, onlyMyCustody]
  );

  const fetchAssetsBundle = useCallback(
    async (mode: 'batch' | 'code', targetPage: number, overrideBatch?: string, searchText = searchRef.current) => {
      const params = buildFilterParams(targetPage, overrideBatch, searchText);
      const [listRes, mRes, cRes, uRes, lRes, usrRes] = await Promise.all([
        mode === 'batch'
          ? api.get<PagedAssetsResponse<AssetBatchSummaryItem>>('/assets/batches', { params })
          : api.get<PagedAssetsResponse<AssetItem>>('/assets/paged', { params }),
        api.get<AssetModel[]>('/models'),
        api.get<AssetCategory[]>('/categories'),
        api.get<OrganizationUnit[]>('/org-units'),
        api.get<LocationItem[]>('/locations'),
        isAdmin ? api.get<AssignableUserItem[]>('/transfers/assignable-users') : Promise.resolve({ data: [] as AssignableUserItem[] }),
      ]);
      return {
        mode,
        listData: listRes.data,
        models: mRes.data,
        categories: cRes.data,
        units: uRes.data,
        locations: lRes.data,
        users: usrRes.data,
      };
    },
    [buildFilterParams, isAdmin]
  );

  const applyAssetsBundle = (bundle: Awaited<ReturnType<typeof fetchAssetsBundle>>) => {
    if (bundle.mode === 'batch') {
      setBatches((bundle.listData as PagedAssetsResponse<AssetBatchSummaryItem>).items);
    } else {
      setAssets((bundle.listData as PagedAssetsResponse<AssetItem>).items);
    }
    setTotalCount(bundle.listData.totalCount);
    setTotalPages(bundle.listData.totalPages);
    setAvailableVouchers(bundle.listData.availableReceiptVouchers ?? []);
    setAvailableYears(bundle.listData.availablePurchaseYears ?? []);
    setModels(bundle.models);
    setCategories(bundle.categories);
    setUnits(bundle.units);
    setLocations(bundle.locations);
    if (isAdmin) setAssignableUsers(bundle.users);
    if (bundle.models.length > 0) setModelId((prev) => prev || bundle.models[0].id);
    if (bundle.categories.length > 0) setQmCatId((prev) => prev || bundle.categories[0].id);
    if (bundle.units.length > 0) {
      const u = bundle.units.find((x) => x.code === 'K_CNTT') ?? bundle.units[0];
      setAllocUnitId((prev) => prev || u.id);
      setDocArchiveUnitId((prev) => prev || u.id);
    }
    if (bundle.locations.length > 0) {
      const l = bundle.locations.find((x) => x.code === 'G8_301') ?? bundle.locations[0];
      setAllocLocId((prev) => prev || l.id);
    }
  };

  const loadData = async (overrideMode?: 'batch' | 'code', overridePage?: number, overrideBatch?: string) => {
    setError(null);
    const mode = overrideMode ?? viewMode;
    const targetPage = overridePage ?? page;
    try {
      const bundle = await fetchAssetsBundle(mode, targetPage, overrideBatch, search);
      applyAssetsBundle(bundle);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  useEffect(() => {
    let active = true;
    fetchAssetsBundle(viewMode, page)
      .then((bundle) => {
        if (!active) return;
        applyAssetsBundle(bundle);
        setError(null);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      });
    return () => {
      active = false;
    };
  }, [fetchAssetsBundle, viewMode, page]);

  const handleResetFilters = () => {
    setSearch('');
    searchRef.current = '';
    setFilterBatchCode('');
    setFilterVoucher('');
    setFilterYear('');
    setFilterUnit('');
    setFilterLocation('');
    setFilterAssetClass('');
    setFilterCategory('');
    setFilterStatus('');
    setOnlyMyCustody(false);
    setSortBy('name');
    setSortDir('asc');
    setPage(1);
    setPageSize(30);
  };

  const handleExportExcel = async (type: 'summary' | 'list') => {
    try {
      const endpoint = type === 'summary' ? '/assets/export/summary-excel' : '/assets/export/list-excel';
      const fileName = type === 'summary' ? 'ThongKe_TaiSan_DonVi_NTU.xlsx' : 'DanhSach_TaiSan_TheoMa_NTU.xlsx';
      const res = await api.get(endpoint, { params: buildFilterParams(1, undefined, search), responseType: 'blob' });
      const url = URL.createObjectURL(res.data);
      const a = document.createElement('a');
      a.href = url;
      a.download = fileName;
      a.click();
      URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openDetail = async (id: string) => {
    try {
      const { data } = await api.get<AssetDetailResponse>(`/assets/${id}`);
      setDetail(data);
      setRevalCost(String(data.asset.originalCost));
      const qr = await QRCode.toDataURL(data.asset.qrCode, { width: 160, margin: 1 });
      setQrDataUrl(qr);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleCreate = async (e: React.FormEvent) => {
    e.preventDefault();
    setError(null);
    const qty = Math.max(1, Math.min(200, Number(batchQty) || 1));
    const selectedModel = models.find((m) => m.id === modelId);
    const isNaturalResource = selectedModel?.assetClass === 'NATURAL_RESOURCE';
    try {
      const { data } = await api.post<CreateAssetBatchResult>('/assets/batch', {
        batchCode: code,
        name,
        modelId,
        quantity: qty,
        receiptVoucherNo: voucherNo.trim() || null,
        purchaseYear: purchaseYear ? Number(purchaseYear) : null,
        fundingSource: funding,
        usagePurpose: purpose,
        unitPrice: Number(originalCost) || 0,
        isStateSecret: isSecret,
        isPhysicalInventoryOnly: isNaturalResource,
        isPendingAccountingValuation: !isNaturalResource && Number(originalCost) <= 0,
        customSpecsJson: specsJson,
      });
      setShowCreate(false);
      setCode('');
      setName('');
      setBatchQty('1');
      setNotice(
        qty > 1
          ? `Đã nhập lô ${data.batchCode} gồm ${data.createdCount} phiên bản (${data.firstAssetCode} → ${data.lastAssetCode}) vào kho (IN_STOCK) & tự động sinh mã QR.`
          : `Đã nhập kho tài sản ${data.firstAssetCode} (trạng thái IN_STOCK theo Điều 17.6 QĐ 686) và tự động sinh mã QR.`
      );
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleQuickCreateModel = async () => {
    if (!qmCode.trim() || !qmName.trim() || !qmCatId || !qmManufacturer.trim()) {
      setError('Vui lòng nhập đầy đủ Mã dòng, Tên dòng thiết bị, Danh mục và Hãng sản xuất.');
      return;
    }
    setQmSaving(true);
    setError(null);
    try {
      const { data } = await api.post<AssetModel>('/models', {
        code: qmCode.trim(),
        name: qmName.trim(),
        categoryId: qmCatId,
        manufacturer: qmManufacturer.trim(),
        maintenanceIntervalDays: qmInterval ? Number(qmInterval) : null,
        defaultSpecsJson: '{}',
      });
      setModels((prev) => [...prev, data].sort((a, b) => a.code.localeCompare(b.code)));
      setModelId(data.id);
      if (!name.trim()) setName(data.name);
      setQmCode('');
      setQmName('');
      setQmManufacturer('');
      setShowQuickModel(false);
      setNotice(`Đã thêm dòng thiết bị mới "${data.code} — ${data.name}" và tự động chọn.`);
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setQmSaving(false);
    }
  };

  const handleAllocate = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!allocAsset) return;
    setError(null);
    try {
      const { data } = await api.post(`/assets/${allocAsset.id}/allocate`, {
        managingUnitId: allocUnitId,
        homeLocationId: allocLocId,
        operatorUserId: allocOperatorId || null,
        documentRefNo: allocDocRef,
        quotaExceptionReason: allocQuotaReason.trim() || null,
      });
      setAllocAsset(null);
      setAllocOperatorId('');
      setAllocQuotaReason('');
      setNotice(data.quotaWarningMessage || `Đã cấp phát bàn giao ${allocAsset.assetCode} thành công (IN_USE).`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleReclaim = async (a: AssetItem) => {
    const reason = window.prompt(`Nhập lý do thu hồi tài sản ${a.assetCode} (Điều 25 QĐ 686):`, 'Không còn nhu cầu sử dụng / thu hồi về Trường');
    if (!reason) return;
    try {
      await api.post(`/assets/${a.id}/reclaim`, { reason, decisionRefNo: `QD-TH-${Date.now().toString().slice(-4)}` });
      setNotice(`Đã thu hồi ${a.assetCode} về trạng thái RECLAIMED (khóa tháo dỡ bộ phận BR-07).`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleRevalue = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    setError(null);
    try {
      await api.post(`/assets/${detail.asset.id}/revaluations`, {
        reason: revalReason,
        newOriginalCost: Number(revalCost),
        decisionNo: revalDecision,
        note: 'Đánh giá lại theo Điều 33 QĐ 686',
      });
      setRevalDecision('');
      await openDetail(detail.asset.id);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleAddDoc = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!detail) return;
    try {
      await api.post(`/assets/${detail.asset.id}/documents`, {
        docType: 'HANDOVER_MINUTES',
        fileName: docFileName,
        fileUrl: `/uploads/docs/${docFileName}`,
        physicalArchiveUnitId: docArchiveUnitId,
        archiveLocationNote: 'Tủ hồ sơ đơn vị (BR-22)',
      });
      setDocFileName('');
      await openDetail(detail.asset.id);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDownloadAssetTemplate = async () => {
    setError(null);
    try {
      const res = await api.get('/assets/import-template', { responseType: 'blob' });
      const url = window.URL.createObjectURL(new Blob([res.data]));
      const a = document.createElement('a');
      a.href = url;
      a.download = 'Mau_DongBo_TaiSan_NTU.xlsx';
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleBulkImport = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!importFile) return;
    const form = new FormData();
    form.append('file', importFile);
    try {
      const { data } = await api.post<BulkImportAssetsResult>('/assets/import', form, {
        headers: { 'Content-Type': 'multipart/form-data' },
      });
      setImportResult(data);
      setNotice(`Đã đồng bộ file Excel.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const openEditAsset = (a: AssetItem) => {
    setEditAsset(a);
    setEditName(a.name);
    setEditPurpose(a.usagePurpose);
    setEditOperatorId(a.operatorUserId ?? '');
    setEditInsNo(a.insurancePolicyNo ?? '');
    setEditInsExpiry(a.insuranceExpiry ?? '');
    setEditSecret(a.isStateSecret);
    setEditSpecs(a.customSpecsJson || '{}');
  };

  const handleUpdateAsset = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!editAsset) return;
    setError(null);
    setNotice(null);
    try {
      await api.put(`/assets/${editAsset.id}`, {
        name: editName,
        usagePurpose: editPurpose,
        insurancePolicyNo: editInsNo.trim() || null,
        insuranceExpiry: editInsExpiry || null,
        isStateSecret: editSecret,
        originalCostAttempt: null,
        customSpecsJson: editSpecs,
        operatorUserId: editOperatorId || null,
      });
      setEditAsset(null);
      setNotice(`Đã cập nhật thông tin tài sản ${editAsset.assetCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const handleDeleteAsset = async (a: AssetItem) => {
    if (!window.confirm(`Xác nhận XÓA hồ sơ tài sản ${a.assetCode} (${a.name})?\nChỉ tài sản trong kho (IN_STOCK) chưa phát sinh chứng từ mới được xóa.`)) return;
    setError(null);
    setNotice(null);
    try {
      await api.delete(`/assets/${a.id}`);
      setNotice(`Đã xóa hồ sơ tài sản ${a.assetCode}.`);
      await loadData();
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  return (
    <div className="space-y-5">
      <div className="flex flex-col gap-3">
        <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
          <div className="min-w-0">
            <h1 className="text-xl font-bold text-slate-900">Tài sản đơn vị & Tài sản theo mã (Lô ↔ Phiên bản)</h1>
            <p className="text-sm text-slate-500 mt-0.5">
              Chuẩn qlts.ntu.edu.vn & QĐ 686 · Nhập theo lô tự sinh mã <span className="font-mono">.01→.N</span> · 2 báo cáo Excel thống kê.
            </p>
          </div>
          <div className="flex items-center gap-2 shrink-0 flex-wrap">
            <button
              onClick={() => void handleExportExcel('summary')}
              className="px-3 py-2 text-xs font-semibold bg-white border border-slate-300 text-slate-700 hover:bg-slate-50 rounded-lg inline-flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer"
            >
              <Download className="w-3.5 h-3.5 text-[#0B3D91] shrink-0" />
              Xuất thống kê ĐV
            </button>
            <button
              onClick={() => void handleExportExcel('list')}
              className="px-3 py-2 text-xs font-semibold bg-white border border-slate-300 text-slate-700 hover:bg-slate-50 rounded-lg inline-flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer"
            >
              <Download className="w-3.5 h-3.5 text-emerald-600 shrink-0" />
              Xuất theo bộ lọc
            </button>
            {isAdmin && (
              <>
                <button
                  onClick={() => { setImportResult(null); setImportFile(null); setShowImport(true); }}
                  className="px-3 py-2 text-xs font-semibold bg-white border border-slate-300 text-slate-700 hover:bg-slate-50 rounded-lg inline-flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer"
                >
                  <FileSpreadsheet className="w-3.5 h-3.5 text-emerald-600 shrink-0" />
                  Đồng bộ Excel
                </button>
                <button
                  onClick={() => setShowCreate(true)}
                  className="px-3.5 py-2 text-xs font-semibold bg-[#0B3D91] hover:bg-[#072A66] text-white rounded-lg inline-flex items-center gap-1.5 whitespace-nowrap shrink-0 cursor-pointer"
                >
                  <PackagePlus className="w-4 h-4 shrink-0" />
                  Nhập lô / Tài sản mới
                </button>
              </>
            )}
          </div>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2">
          <div className="inline-flex flex-wrap w-fit shrink-0 rounded-lg bg-slate-200/70 p-1 gap-0.5">
            <button
              onClick={() => { setViewMode('batch'); setFilterBatchCode(''); setPage(1); }}
              className={`px-3.5 py-1.5 text-sm font-medium rounded-md whitespace-nowrap shrink-0 cursor-pointer transition-colors ${viewMode === 'batch' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}
            >
              Tài sản đơn vị (theo lô)
            </button>
            <button
              onClick={() => { setViewMode('code'); setPage(1); }}
              className={`px-3.5 py-1.5 text-sm font-medium rounded-md whitespace-nowrap shrink-0 cursor-pointer transition-colors ${viewMode === 'code' ? 'bg-white text-[#0B3D91] shadow-xs' : 'text-slate-600 hover:text-slate-900'}`}
            >
              Tài sản theo mã (phiên bản)
            </button>
          </div>
          <div className="flex flex-wrap items-center gap-2">
            <button
              onClick={() => { setOnlyMyCustody((v) => !v); setPage(1); }}
              className={`px-3 py-1.5 text-xs font-semibold rounded-lg border cursor-pointer whitespace-nowrap transition-colors ${
                onlyMyCustody
                  ? 'bg-teal-600 text-white border-teal-600'
                  : 'bg-white text-teal-800 border-teal-300 hover:bg-teal-50'
              }`}
            >
              {onlyMyCustody ? '✓ Đang lọc: Phòng & TB tôi phụ trách' : 'Phòng & TB tôi phụ trách'}
            </button>
            {filterBatchCode && (
              <button
                onClick={() => { setFilterBatchCode(''); setPage(1); }}
                className="inline-flex items-center gap-1 px-2.5 py-1 text-xs font-semibold bg-blue-50 text-[#0B3D91] border border-blue-200 rounded-full cursor-pointer whitespace-nowrap"
              >
                Đang lọc lô: <span className="font-mono">{filterBatchCode}</span> <X className="w-3.5 h-3.5" />
              </button>
            )}
          </div>
        </div>
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {/* NTU Standard Filter Bar */}
      <div className="bg-white rounded-xl border border-slate-200 p-4 space-y-3">
        <div className="grid grid-cols-1 sm:grid-cols-2 lg:grid-cols-4 gap-2.5">
          <div className="relative sm:col-span-2">
            <Search className="w-4 h-4 text-slate-400 absolute left-3 top-1/2 -translate-y-1/2" />
            <input
              value={search}
              onChange={(e) => {
                setSearch(e.target.value);
                searchRef.current = e.target.value;
              }}
              onKeyDown={(e) => {
                if (e.key === 'Enter') {
                  setPage(1);
                  void loadData(undefined, 1);
                }
              }}
              placeholder="Từ khóa (Mã lô, Mã TS, Mã QR, Tên thiết bị, Phiếu nhập)..."
              className="w-full pl-9 pr-3 py-2 text-sm border border-slate-300 rounded-lg"
            />
          </div>
          <select value={filterVoucher} onChange={(e) => { setFilterVoucher(e.target.value); setPage(1); }} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
            <option value="">-- Tất cả phiếu nhập --</option>
            {availableVouchers.map((v) => <option key={v} value={v}>{v}</option>)}
          </select>
          <select value={filterYear} onChange={(e) => { setFilterYear(e.target.value); setPage(1); }} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
            <option value="">-- Tất cả năm mua --</option>
            {availableYears.map((y) => <option key={y} value={y}>Năm {y}</option>)}
          </select>

          <select value={filterUnit} onChange={(e) => { setFilterUnit(e.target.value); setPage(1); }} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
            <option value="">-- Tất cả đơn vị --</option>
            {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
          </select>
          <select value={filterLocation} onChange={(e) => { setFilterLocation(e.target.value); setPage(1); }} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
            <option value="">-- Tất cả bộ phận SD / phòng --</option>
            {locations.map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}
          </select>
          <select value={filterAssetClass} onChange={(e) => { setFilterAssetClass(e.target.value); setPage(1); }} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
            <option value="">-- Tất cả loại nhóm TS --</option>
            <option value="TANGIBLE">Tài sản hữu hình</option>
            <option value="INTANGIBLE">Tài sản vô hình / Phần mềm</option>
            <option value="CONSUMABLE">Vật tiêu hao</option>
            <option value="NATURAL_RESOURCE">Tài nguyên (kiểm kê hiện vật)</option>
          </select>
          <select value={filterCategory} onChange={(e) => { setFilterCategory(e.target.value); setPage(1); }} className="px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
            <option value="">-- Tất cả loại tài sản --</option>
            {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
          </select>
        </div>

        <div className="flex flex-wrap items-center justify-between gap-2.5 pt-1 border-t border-slate-100">
          <div className="flex flex-wrap items-center gap-2 text-xs">
            <select value={filterStatus} onChange={(e) => { setFilterStatus(e.target.value); setPage(1); }} className="px-2.5 py-1.5 border border-slate-300 rounded-lg bg-white">
              <option value="">Tất cả trạng thái</option>
              {(Object.keys(ASSET_STATUS_LABELS) as AssetStatus[]).map((s) => (
                <option key={s} value={s}>{ASSET_STATUS_LABELS[s].label}</option>
              ))}
            </select>
            <div className="inline-flex items-center gap-1.5">
              <span className="text-slate-500">Số dòng:</span>
              <select value={pageSize} onChange={(e) => { setPageSize(Number(e.target.value)); setPage(1); }} className="px-2 py-1.5 border border-slate-300 rounded-lg bg-white">
                {[15, 30, 50, 100].map((sz) => <option key={sz} value={sz}>{sz}</option>)}
              </select>
            </div>
            <div className="inline-flex items-center gap-1.5">
              <span className="text-slate-500">Sắp xếp:</span>
              <select value={sortBy} onChange={(e) => setSortBy(e.target.value)} className="px-2 py-1.5 border border-slate-300 rounded-lg bg-white">
                <option value="name">Tên tài sản</option>
                <option value="code">Mã thiết bị</option>
                <option value="year">Năm mua</option>
                <option value="cost">Đơn giá</option>
                {viewMode === 'batch' && <option value="qty">Số lượng</option>}
              </select>
              <select value={sortDir} onChange={(e) => setSortDir(e.target.value as 'asc' | 'desc')} className="px-2 py-1.5 border border-slate-300 rounded-lg bg-white">
                <option value="asc">Tăng</option>
                <option value="desc">Giảm</option>
              </select>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <button onClick={() => { setPage(1); void loadData(undefined, 1); }} className="px-3.5 py-1.5 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer whitespace-nowrap">
              Tìm kiếm
            </button>
            <button onClick={handleResetFilters} className="px-3 py-1.5 text-xs font-semibold bg-slate-100 hover:bg-slate-200 text-slate-700 rounded-lg cursor-pointer whitespace-nowrap">
              Xóa lọc
            </button>
          </div>
        </div>
      </div>

      {/* Pagination Bar */}
      <div className="flex flex-wrap items-center justify-between gap-2 text-xs">
        <div className="text-slate-600">
          Tổng cộng: <strong className="text-slate-900">{totalCount}</strong> {viewMode === 'batch' ? 'lô tài sản' : 'phiên bản tài sản'} · Trang <strong>{page}/{totalPages}</strong>
        </div>
        {totalPages > 1 && (
          <div className="inline-flex items-center gap-1">
            <button disabled={page <= 1} onClick={() => setPage((p) => Math.max(1, p - 1))} className="px-2.5 py-1 rounded border bg-white disabled:opacity-40 cursor-pointer">Trước</button>
            {Array.from({ length: Math.min(totalPages, 7) }, (_, idx) => idx + 1).map((pNum) => (
              <button key={pNum} onClick={() => setPage(pNum)} className={`px-2.5 py-1 rounded border cursor-pointer ${pNum === page ? 'bg-[#0B3D91] text-white border-[#0B3D91] font-semibold' : 'bg-white text-slate-700 hover:bg-slate-50'}`}>
                {pNum}
              </button>
            ))}
            <button disabled={page >= totalPages} onClick={() => setPage((p) => Math.min(totalPages, p + 1))} className="px-2.5 py-1 rounded border bg-white disabled:opacity-40 cursor-pointer">Sau</button>
          </div>
        )}
      </div>

      {/* TABLE: BATCH VIEW (Tài sản đơn vị) OR CODE VIEW (Tài sản theo mã) */}
      {viewMode === 'batch' ? (
        <div className="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
          <div className="overflow-x-auto">
            <table className="w-full text-sm text-left">
              <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
                <tr>
                  <th className="px-3.5 py-3 text-center">#</th>
                  <th className="px-3.5 py-3">Mã thiết bị</th>
                  <th className="px-3.5 py-3">Tên thiết bị</th>
                  <th className="px-3.5 py-3">Loại thiết bị</th>
                  <th className="px-3.5 py-3">Phiếu nhập</th>
                  <th className="px-3.5 py-3">Đơn vị</th>
                  <th className="px-3.5 py-3 text-center">Năm mua</th>
                  <th className="px-3.5 py-3 text-center">Số lượng</th>
                  <th className="px-3.5 py-3 text-right">Đơn giá</th>
                  <th className="px-3.5 py-3 text-right">Xem mã</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-slate-100">
                {batches.length === 0 ? (
                  <tr><td colSpan={10} className="px-4 py-8 text-center text-slate-400">Không tìm thấy lô tài sản nào phù hợp bộ lọc.</td></tr>
                ) : (
                  batches.map((b, idx) => (
                    <tr key={`${b.batchCode}-${b.managingUnitId}`} className="hover:bg-slate-50/70 transition-colors">
                      <td className="px-3.5 py-3 text-center text-xs text-slate-500 tabular-nums">{(page - 1) * pageSize + idx + 1}</td>
                      <td className="px-3.5 py-3 font-mono font-semibold text-[#0B3D91] whitespace-nowrap">{b.batchCode}</td>
                      <td className="px-3.5 py-3 font-medium text-slate-900 min-w-[200px]">{b.name}</td>
                      <td className="px-3.5 py-3 text-xs text-slate-600">{b.categoryName}</td>
                      <td className="px-3.5 py-3 text-xs font-mono whitespace-nowrap">{b.receiptVoucherNo ?? '—'}</td>
                      <td className="px-3.5 py-3 text-xs text-slate-700 min-w-[140px]">{b.managingUnitName}</td>
                      <td className="px-3.5 py-3 text-center text-xs font-mono whitespace-nowrap tabular-nums">{b.purchaseYear ?? '—'}</td>
                      <td className="px-3.5 py-3 text-center whitespace-nowrap">
                        <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 text-xs font-bold font-mono rounded-full bg-blue-50 text-[#0B3D91] border border-blue-200 tabular-nums">
                          {b.quantityInUnit}/{b.totalQuantityInBatch}
                        </span>
                      </td>
                      <td className="px-3.5 py-3 text-right font-mono text-xs font-semibold whitespace-nowrap tabular-nums">{fmtVnd(b.unitPrice)}</td>
                      <td className="px-3.5 py-3 text-right whitespace-nowrap">
                        <button
                          onClick={() => { setFilterBatchCode(b.batchCode); setViewMode('code'); setPage(1); }}
                          title={`Xem ${b.quantityInUnit} phiên bản trong lô ${b.batchCode}`}
                          className="p-1.5 text-emerald-700 bg-emerald-50 hover:bg-emerald-100 rounded-lg cursor-pointer inline-flex items-center justify-center"
                        >
                          <Eye className="w-4 h-4" />
                        </button>
                      </td>
                    </tr>
                  ))
                )}
              </tbody>
            </table>
          </div>
        </div>
      ) : (
      <div className="bg-white rounded-xl border border-slate-200 overflow-hidden shadow-xs">
        <div className="overflow-x-auto">
          <table className="w-full text-sm text-left">
            <thead className="bg-slate-50 border-b border-slate-200 text-xs uppercase text-slate-500">
              <tr>
                <th className="px-3.5 py-3">Mã TS / QR</th>
                <th className="px-3.5 py-3">Tên tài sản & Nhóm</th>
                <th className="px-3.5 py-3">Đơn vị / Vị trí</th>
                <th className="px-3.5 py-3 text-right">Nguyên giá / Còn lại</th>
                <th className="px-3.5 py-3">Trạng thái</th>
                <th className="px-3.5 py-3 text-right">Nghiệp vụ</th>
              </tr>
            </thead>
            <tbody className="divide-y divide-slate-100">
              {assets.map((a) => (
                <tr key={a.id} className="hover:bg-slate-50/70 transition-colors">
                  <td className="px-3.5 py-3 whitespace-nowrap">
                    <div className="font-mono font-semibold text-[#0B3D91]">{a.assetCode}</div>
                    <div className="text-[10px] font-mono text-slate-400 flex items-center gap-1 whitespace-nowrap">
                      <QrCode className="w-3 h-3 shrink-0" /> {a.qrCode.replace('NTU-QR-', '')}
                    </div>
                  </td>
                  <td className="px-3.5 py-3 min-w-[200px]">
                    <div className="font-medium text-slate-900 flex items-center gap-1.5 flex-wrap">
                      <span>{a.name}</span>
                      {a.isStateSecret && (
                        <span className="inline-flex items-center whitespace-nowrap shrink-0 px-1.5 py-0.5 text-[10px] font-bold bg-rose-100 text-rose-700 rounded">BÍ MẬT NN</span>
                      )}
                      {a.isBuildingOrFacility && a.originalCost >= 500_000_000 && (
                        <span className="inline-flex items-center whitespace-nowrap shrink-0 px-1.5 py-0.5 text-[10px] font-bold bg-purple-100 text-purple-700 rounded">&ge; 500TR (BỘ GD)</span>
                      )}
                      {a.isPendingAccountingValuation && (
                        <span className="inline-flex items-center whitespace-nowrap shrink-0 px-1.5 py-0.5 text-[10px] font-bold bg-amber-100 text-amber-800 rounded">CHỜ ĐỊNH GIÁ</span>
                      )}
                    </div>
                    <div className="text-xs text-slate-500 mt-0.5">{a.categoryName} · {FUNDING_LABELS[a.fundingSource]}</div>
                  </td>
                  <td className="px-3.5 py-3 text-xs min-w-[140px] max-w-[200px]">
                    <div className="font-medium text-slate-800">{a.managingUnitName}</div>
                    <div className="text-slate-400 mt-0.5">{a.currentLocationName ?? 'Chưa gắn phòng'}</div>
                  </td>
                  <td className="px-3.5 py-3 text-right font-mono text-xs whitespace-nowrap tabular-nums">
                    <div className="font-semibold text-slate-900">{a.isPhysicalInventoryOnly ? 'Hiện vật' : fmtVnd(a.originalCost)}</div>
                    {!a.isPhysicalInventoryOnly && <div className="text-slate-400 mt-0.5">CL: {fmtVnd(a.remainingValue)}</div>}
                  </td>
                  <td className="px-3.5 py-3 whitespace-nowrap">
                    <span className={`inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold rounded-full border ${ASSET_STATUS_LABELS[a.status]?.color}`}>
                      {ASSET_STATUS_LABELS[a.status]?.label ?? a.status}
                    </span>
                  </td>
                  <td className="px-3.5 py-3 text-right whitespace-nowrap">
                    <div className="inline-flex items-center gap-1">
                      <button
                        onClick={() => void openDetail(a.id)}
                        title="Chi tiết, Mã QR & Đánh giá lại"
                        className="p-1.5 text-slate-600 hover:text-[#0B3D91] hover:bg-blue-50 rounded-lg cursor-pointer"
                      >
                        <Eye className="w-4 h-4" />
                      </button>
                      {isAdmin && (
                        <button
                          onClick={() => openEditAsset(a)}
                          title="Chỉnh sửa thông tin tài sản"
                          className="p-1.5 text-slate-600 hover:text-amber-700 hover:bg-amber-50 rounded-lg cursor-pointer"
                        >
                          <Pencil className="w-4 h-4" />
                        </button>
                      )}
                      {isAdmin && a.status === 'IN_STOCK' && (
                        <button
                          onClick={() => setAllocAsset(a)}
                          title="Cấp phát bàn giao (WF-02)"
                          className="px-2 py-1 text-xs font-semibold text-emerald-700 bg-emerald-50 hover:bg-emerald-100 rounded-lg inline-flex items-center gap-1 cursor-pointer"
                        >
                          <ArrowUpRight className="w-3.5 h-3.5" /> Cấp phát
                        </button>
                      )}
                      {canReclaim && a.status === 'IN_USE' && (
                        <button
                          onClick={() => void handleReclaim(a)}
                          title="Thu hồi tài sản (WF-05)"
                          className="p-1.5 text-orange-600 hover:bg-orange-50 rounded-lg cursor-pointer"
                        >
                          <RotateCcw className="w-4 h-4" />
                        </button>
                      )}
                      {isAdmin && a.status === 'IN_STOCK' && (
                        <button
                          onClick={() => void handleDeleteAsset(a)}
                          title="Xóa tài sản chưa cấp phát"
                          className="p-1.5 text-slate-600 hover:text-rose-700 hover:bg-rose-50 rounded-lg cursor-pointer"
                        >
                          <Trash2 className="w-4 h-4" />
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

      {/* Modal: Nhập kho tài sản mới (BR-02) */}
      {showCreate && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-xl w-full max-h-[92vh] overflow-y-auto p-6 space-y-4">
            <div className="flex items-center justify-between">
              <h2 className="text-lg font-bold text-slate-900">Nhập kho Tài sản theo Lô / Cá thể (IN_STOCK — BR-02)</h2>
              <button onClick={() => setShowCreate(false)}><X className="w-5 h-5 text-slate-400" /></button>
            </div>
            <form onSubmit={handleCreate} className="space-y-3.5">
              <div className="grid grid-cols-2 sm:grid-cols-4 gap-3">
                <div className="col-span-2">
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Mã lô / Mã tài sản *</label>
                  <input required value={code} onChange={(e) => setCode(e.target.value)} placeholder="VD: COMP-2026-0001" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg font-mono" />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Số lượng lô *</label>
                  <input type="number" min={1} max={200} required value={batchQty} onChange={(e) => setBatchQty(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg font-mono" />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Năm mua</label>
                  <input type="number" min={2000} max={2035} value={purchaseYear} onChange={(e) => setPurchaseYear(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg font-mono" />
                </div>
              </div>
              {code.trim() && Number(batchQty) > 1 && (
                <div className="px-3 py-2 rounded-lg bg-blue-50 border border-blue-200 text-xs text-[#0B3D91]">
                  Sẽ tự động sinh <strong>{Number(batchQty)}</strong> phiên bản: <span className="font-mono font-semibold">{code.trim().toUpperCase()}.01</span> → <span className="font-mono font-semibold">{code.trim().toUpperCase()}.{String(Number(batchQty)).padStart(Number(batchQty) >= 100 ? 3 : 2, '0')}</span> (mỗi máy có 1 mã QR riêng).
                </div>
              )}
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Phiếu nhập / Nguồn mua</label>
                  <input value={voucherNo} onChange={(e) => setVoucherNo(e.target.value)} placeholder="VD: KHTC" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg font-mono" />
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn giá / máy (VNĐ) *</label>
                  <input type="number" min={0} required value={originalCost} onChange={(e) => setOriginalCost(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg font-mono" />
                </div>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Tên tài sản *</label>
                <input required value={name} onChange={(e) => setName(e.target.value)} placeholder="VD: Máy chiếu Sony Laser VPL-PHZ61" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
              </div>
              <div>
                <div className="flex items-center justify-between gap-2 mb-1">
                  <label className="block text-xs font-semibold text-slate-700">Dòng thiết bị (AssetModel) *</label>
                  <div className="flex items-center gap-2.5 text-[11px]">
                    <button
                      type="button"
                      onClick={() => setShowQuickModel((v) => !v)}
                      className="text-[#0B3D91] font-semibold hover:underline inline-flex items-center gap-0.5 cursor-pointer"
                    >
                      <Plus className="w-3.5 h-3.5" /> {showQuickModel ? 'Đóng thêm nhanh' : 'Thêm dòng thiết bị mới'}
                    </button>
                    <span className="text-slate-300">|</span>
                    <Link to="/inventory?tab=models" className="text-slate-500 hover:text-[#0B3D91] hover:underline">
                      Quản lý toàn bộ
                    </Link>
                  </div>
                </div>
                <select value={modelId} onChange={(e) => setModelId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  {models.map((m) => <option key={m.id} value={m.id}>{m.code} — {m.name} ({m.categoryName})</option>)}
                </select>

                {showQuickModel && (
                  <div className="mt-2.5 p-3 rounded-xl bg-blue-50/70 border border-blue-200 space-y-2.5">
                    <div className="text-xs font-bold text-[#0B3D91]">Thêm nhanh Dòng thiết bị mới vào hệ thống</div>
                    <div className="grid grid-cols-2 gap-2">
                      <input
                        value={qmCode}
                        onChange={(e) => setQmCode(e.target.value)}
                        placeholder="Mã dòng (VD: MOD_PROJ_SONY)"
                        className="px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg font-mono"
                      />
                      <select
                        value={qmCatId}
                        onChange={(e) => setQmCatId(e.target.value)}
                        className="px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg"
                      >
                        {categories.map((c) => <option key={c.id} value={c.id}>{c.name}</option>)}
                      </select>
                    </div>
                    <div className="grid grid-cols-3 gap-2">
                      <input
                        value={qmName}
                        onChange={(e) => setQmName(e.target.value)}
                        placeholder="Tên dòng TB (VD: Máy chiếu Sony)"
                        className="col-span-2 px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg"
                      />
                      <input
                        value={qmManufacturer}
                        onChange={(e) => setQmManufacturer(e.target.value)}
                        placeholder="Hãng SX (Sony)"
                        className="px-2.5 py-1.5 text-xs bg-white border border-slate-300 rounded-lg"
                      />
                    </div>
                    <div className="flex items-center justify-between gap-2">
                      <div className="flex items-center gap-1.5 text-xs text-slate-600">
                        <span>Bảo trì định kỳ (ngày):</span>
                        <input
                          type="number"
                          min={0}
                          value={qmInterval}
                          onChange={(e) => setQmInterval(e.target.value)}
                          className="w-20 px-2 py-1 text-xs bg-white border border-slate-300 rounded-lg"
                        />
                      </div>
                      <button
                        type="button"
                        disabled={qmSaving}
                        onClick={() => void handleQuickCreateModel()}
                        className="px-3 py-1.5 text-xs font-semibold bg-[#0B3D91] text-white rounded-lg hover:bg-[#072A66] cursor-pointer disabled:opacity-50"
                      >
                        {qmSaving ? 'Đang lưu...' : 'Lưu & Chọn dòng này'}
                      </button>
                    </div>
                  </div>
                )}
              </div>
              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Nguồn hình thành (Điều 7.2)</label>
                  <select value={funding} onChange={(e) => setFunding(e.target.value as FundingSource)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                    {(Object.keys(FUNDING_LABELS) as FundingSource[]).map((k) => <option key={k} value={k}>{FUNDING_LABELS[k]}</option>)}
                  </select>
                </div>
                <div>
                  <label className="block text-xs font-semibold text-slate-700 mb-1">Mục đích sử dụng (Điều 19)</label>
                  <select value={purpose} onChange={(e) => setPurpose(e.target.value as UsagePurpose)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                    <option value="DIRECT_MISSION">Phục vụ trực tiếp GD-ĐT / NCKH</option>
                    <option value="AUXILIARY_SUPPORT">Hoạt động phụ trợ trực tiếp</option>
                    <option value="COMMERCIAL_LEASE_JV">Khai thác / Cho thuê / Liên kết</option>
                  </select>
                </div>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Thông số kỹ thuật động (PostgreSQL JSONB)</label>
                <input value={specsJson} onChange={(e) => setSpecsJson(e.target.value)} className="w-full px-3 py-2 text-xs font-mono border border-slate-300 rounded-lg" />
              </div>
              <label className="flex items-center gap-2 text-xs text-rose-700 font-medium cursor-pointer">
                <input type="checkbox" checked={isSecret} onChange={(e) => setIsSecret(e.target.checked)} />
                <ShieldAlert className="w-4 h-4" /> Tài sản thuộc Bí mật Nhà nước (ẩn khỏi Cổng Công khai — BR-11)
              </label>
              <div className="flex justify-end gap-2 pt-2 border-t">
                <button type="button" onClick={() => setShowCreate(false)} className="px-4 py-2 text-sm text-slate-600 rounded-lg">Hủy</button>
                <button type="submit" className="px-4 py-2 text-sm font-semibold bg-[#0B3D91] text-white rounded-lg cursor-pointer">Nhập kho & Sinh mã QR</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Cấp phát từ kho (WF-02) */}
      {allocAsset && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-md w-full p-6 space-y-4">
            <div className="flex items-center justify-between">
              <h3 className="text-lg font-bold text-slate-900">Cấp phát Bàn giao (WF-02)</h3>
              <button onClick={() => setAllocAsset(null)}><X className="w-5 h-5 text-slate-400" /></button>
            </div>
            <div className="text-xs bg-blue-50 text-[#0B3D91] p-3 rounded-lg">
              Tài sản: <strong>{allocAsset.assetCode}</strong> — {allocAsset.name}
            </div>
            <form onSubmit={handleAllocate} className="space-y-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Đơn vị nhận bàn giao *</label>
                <select value={allocUnitId} onChange={(e) => setAllocUnitId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  {units.map((u) => <option key={u.id} value={u.id}>{u.code} — {u.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Phòng / Vị trí sử dụng *</label>
                <select value={allocLocId} onChange={(e) => setAllocLocId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  {locations.map((l) => <option key={l.id} value={l.id}>{l.code} — {l.name}</option>)}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">KTV / Cán bộ trực tiếp vận hành thiết bị</label>
                <select value={allocOperatorId} onChange={(e) => setAllocOperatorId(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg bg-white">
                  <option value="">-- Chưa chỉ định --</option>
                  {assignableUsers.map((u) => <option key={u.userId} value={u.userId}>{u.employeeCode} — {u.fullName} ({u.unitName})</option>)}
                </select>
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Số Biên bản bàn giao</label>
                <input value={allocDocRef} onChange={(e) => setAllocDocRef(e.target.value)} className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Lý do ngoại lệ (nếu vượt định mức BR-04)</label>
                <input value={allocQuotaReason} onChange={(e) => setAllocQuotaReason(e.target.value)} placeholder="Để trống nếu trong định mức" className="w-full px-3 py-2 text-sm border border-slate-300 rounded-lg" />
              </div>
              <div className="flex justify-end gap-2 pt-2">
                <button type="button" onClick={() => setAllocAsset(null)} className="px-4 py-2 text-sm text-slate-600 rounded-lg">Hủy</button>
                <button type="submit" className="px-4 py-2 text-sm font-semibold bg-emerald-600 text-white rounded-lg cursor-pointer">Xác nhận bàn giao (HT&CNTT)</button>
              </div>
            </form>
          </div>
        </div>
      )}

      {/* Modal: Chi tiết tài sản + Tem QR + Đánh giá lại (BR-15) + Hồ sơ bản cứng (BR-22) */}
      {detail && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-3xl w-full max-h-[92vh] overflow-y-auto p-6 space-y-5">
            <div className="flex items-start justify-between gap-4 border-b pb-4">
              <div className="flex gap-4 items-center">
                {qrDataUrl && (
                  <div className="p-2 border border-slate-200 rounded-xl bg-white text-center shrink-0">
                    <img src={qrDataUrl} alt={detail.asset.qrCode} className="w-28 h-28" />
                    <div className="text-[10px] font-mono font-bold text-[#0B3D91] mt-1">{detail.asset.qrCode}</div>
                  </div>
                )}
                <div>
                  <div className="text-xs font-mono font-bold text-[#0B3D91]">{detail.asset.assetCode}</div>
                  <h2 className="text-lg font-bold text-slate-900">{detail.asset.name}</h2>
                  <div className="text-xs text-slate-500 mt-1">
                    {detail.asset.categoryName} · {detail.asset.managingUnitName} ({detail.asset.currentLocationName ?? 'Kho'})
                  </div>
                  <div className="mt-2 flex flex-wrap gap-2 text-xs">
                    <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 rounded bg-slate-100 font-semibold tabular-nums">Nguyên giá: {fmtVnd(detail.asset.originalCost)}</span>
                    <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 rounded bg-emerald-50 text-emerald-700 font-semibold tabular-nums">Còn lại: {fmtVnd(detail.asset.remainingValue)}</span>
                    {detail.asset.assignedUserName && (
                      <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 rounded bg-blue-50 text-[#0B3D91] font-semibold">Người dùng: {detail.asset.assignedUserName}</span>
                    )}
                    {detail.asset.operatorUserName && (
                      <span className="inline-flex items-center whitespace-nowrap px-2 py-0.5 rounded bg-teal-50 text-teal-800 border border-teal-200 font-semibold">KTV vận hành: {detail.asset.operatorUserName}</span>
                    )}
                  </div>
                </div>
              </div>
              <button onClick={() => setDetail(null)}><X className="w-5 h-5 text-slate-400" /></button>
            </div>

            <div className="text-xs bg-slate-50 p-3 rounded-lg font-mono text-slate-700">
              <strong>Thông số JSONB:</strong> {detail.asset.customSpecsJson}
            </div>

            {/* Đánh giá lại giá trị tài sản (BR-15) */}
            <div className="space-y-2.5">
              <h3 className="text-sm font-bold text-slate-900 flex items-center gap-1.5">
                <Scale className="w-4 h-4 text-[#0B3D91]" />
                Lịch sử Đánh giá lại giá trị (Điều 33 — BR-15)
              </h3>
              {canRevalue && (
                <form onSubmit={handleRevalue} className="grid grid-cols-1 sm:grid-cols-4 gap-2 bg-slate-50 p-3 rounded-lg">
                  <select value={revalReason} onChange={(e) => setRevalReason(e.target.value)} className="px-2.5 py-1.5 text-xs border rounded bg-white">
                    <option value="UPGRADE_EXPANSION">Nâng cấp / Mở rộng</option>
                    <option value="UNACCOUNTED_INITIAL_ASSET">Tài sản chưa hạch toán</option>
                    <option value="AUDIT_REVALUATION">Kiểm kê đánh giá lại</option>
                    <option value="SEVERE_DAMAGE">Hư hỏng nghiêm trọng</option>
                  </select>
                  <input type="number" min={0} required value={revalCost} onChange={(e) => setRevalCost(e.target.value)} placeholder="Nguyên giá mới" className="px-2.5 py-1.5 text-xs border rounded bg-white" />
                  <input required value={revalDecision} onChange={(e) => setRevalDecision(e.target.value)} placeholder="Số QĐ (VD: QD-DGL-01)" className="px-2.5 py-1.5 text-xs border rounded bg-white" />
                  <button type="submit" className="px-3 py-1.5 text-xs font-semibold bg-[#0B3D91] text-white rounded cursor-pointer">Đánh giá lại</button>
                </form>
              )}
              {detail.revaluations.length === 0 ? (
                <div className="text-xs text-slate-400">Chưa có đợt đánh giá lại nào.</div>
              ) : (
                <div className="space-y-1 text-xs">
                  {detail.revaluations.map((r) => (
                    <div key={r.id} className="p-2 border rounded-lg flex justify-between">
                      <span><strong>{r.decisionNo}</strong> ({viEnum(r.reason, REVAL_REASON_VI)}): {fmtVnd(r.oldOriginalCost)} → <strong className="text-emerald-700">{fmtVnd(r.newOriginalCost)}</strong></span>
                      <span className="text-slate-400">{r.approvedByName}</span>
                    </div>
                  ))}
                </div>
              )}
            </div>

            {/* Hồ sơ đính kèm & nơi lưu bản cứng (BR-22) */}
            <div className="space-y-2.5">
              <h3 className="text-sm font-bold text-slate-900 flex items-center gap-1.5">
                <FileText className="w-4 h-4 text-[#0D9488]" />
                Hồ sơ số hóa & Truy vết lưu trữ bản giấy gốc (Điều 35.1 — BR-22)
              </h3>
              {canManageDocuments && (
                <form onSubmit={handleAddDoc} className="grid grid-cols-1 sm:grid-cols-3 gap-2 bg-slate-50 p-3 rounded-lg">
                  <input required value={docFileName} onChange={(e) => setDocFileName(e.target.value)} placeholder="Tên file (VD: HoaDon_VAT.pdf)" className="px-2.5 py-1.5 text-xs border rounded bg-white" />
                  <select value={docArchiveUnitId} onChange={(e) => setDocArchiveUnitId(e.target.value)} className="px-2.5 py-1.5 text-xs border rounded bg-white">
                    {units.map((u) => <option key={u.id} value={u.id}>Bản cứng tại: {u.name}</option>)}
                  </select>
                  <button type="submit" className="px-3 py-1.5 text-xs font-semibold bg-teal-600 text-white rounded cursor-pointer">Thêm hồ sơ</button>
                </form>
              )}
              {detail.documents.length === 0 ? (
                <div className="text-xs text-slate-400">Chưa đính kèm hồ sơ nào.</div>
              ) : (
                <div className="space-y-1 text-xs">
                  {detail.documents.map((d) => (
                    <div key={d.id} className="p-2 border rounded-lg flex justify-between">
                      <span><strong>{d.fileName}</strong> ({viEnum(d.docType, DOC_TYPE_VI)})</span>
                      <span className="text-teal-700 font-medium">Bản gốc tại: {d.physicalArchiveUnitName}</span>
                    </div>
                  ))}
                </div>
              )}
            </div>
          </div>
        </div>
      )}

      {/* Modal: Bulk Import Legacy Assets Excel (WF-10 - Điều 7.3) */}
      {showImport && (
        <div className="fixed inset-0 z-50 bg-slate-900/50 flex items-center justify-center p-4">
          <div className="bg-white rounded-2xl shadow-xl max-w-lg w-full p-6 space-y-4">
            <div className="flex items-center justify-between">
              <h3 className="text-lg font-bold text-slate-900">Đồng bộ Tài sản từ Phần mềm cũ (Điều 7.3)</h3>
              <button onClick={() => setShowImport(false)}><X className="w-5 h-5 text-slate-400" /></button>
            </div>
            <button onClick={() => void handleDownloadAssetTemplate()} className="w-full py-2.5 px-4 rounded-lg border border-dashed border-[#0B3D91] text-[#0B3D91] bg-blue-50/40 text-sm font-medium flex items-center justify-center gap-2 cursor-pointer">
              <Download className="w-4 h-4" /> Tải mẫu Excel chuẩn (Mau_DongBo_TaiSan_NTU.xlsx)
            </button>
            <form onSubmit={handleBulkImport} className="space-y-3">
              <input type="file" accept=".xlsx" required onChange={(e) => setImportFile(e.target.files?.[0] ?? null)} className="w-full text-sm" />
              <button type="submit" disabled={!importFile} className="w-full py-2.5 bg-emerald-600 text-white text-sm font-semibold rounded-lg flex items-center justify-center gap-2 cursor-pointer">
                <Upload className="w-4 h-4" /> Đồng bộ tài sản vào hệ thống
              </button>
            </form>
            {importResult && (
              <div className="p-3 rounded-lg bg-slate-50 border text-xs space-y-1">
                <div>Thành công: <strong className="text-emerald-700">{importResult.createdCount}</strong> / {importResult.totalRows} dòng (Chờ định giá kế toán: <strong>{importResult.pendingValuationCount}</strong> · Lỗi: <strong className="text-rose-700">{importResult.failedCount}</strong>)</div>
                {importResult.errors.map((e, i) => <div key={i} className="text-rose-700">Dòng {e.rowNumber} ({e.employeeCode}): {e.error}</div>)}
              </div>
            )}
          </div>
        </div>
      )}

      {/* Modal: Chỉnh sửa tài sản (BR-15 khóa nguyên giá) */}
      {editAsset && (
        <Modal
          title={`Chỉnh sửa tài sản: ${editAsset.assetCode}`}
          subtitle="Nguyên giá bị khóa theo Điều 33 QĐ 686 — muốn thay đổi nguyên giá hãy dùng chức năng Đánh giá lại trong Xem chi tiết."
          onClose={() => setEditAsset(null)}
        >
          <form onSubmit={handleUpdateAsset} className="space-y-3 text-sm">
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Tên tài sản *</label>
              <input required value={editName} onChange={(e) => setEditName(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Mục đích sử dụng</label>
              <select value={editPurpose} onChange={(e) => setEditPurpose(e.target.value as UsagePurpose)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                <option value="DIRECT_MISSION">Phục vụ trực tiếp đào tạo & NCKH</option>
                <option value="AUXILIARY_SUPPORT">Phục vụ phụ trợ / hành chính</option>
                <option value="COMMERCIAL_LEASE_JV">Kinh doanh, cho thuê, liên doanh liên kết</option>
              </select>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">KTV / Cán bộ trực tiếp vận hành thiết bị</label>
              <select value={editOperatorId} onChange={(e) => setEditOperatorId(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg bg-white">
                <option value="">-- Chưa chỉ định / Bàn giao trống --</option>
                {assignableUsers.map((u) => (
                  <option key={u.userId} value={u.userId}>{u.employeeCode} — {u.fullName} ({u.unitName})</option>
                ))}
              </select>
            </div>
            <div className="grid grid-cols-2 gap-3">
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Số hợp đồng bảo hiểm</label>
                <input value={editInsNo} onChange={(e) => setEditInsNo(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
              <div>
                <label className="block text-xs font-semibold text-slate-700 mb-1">Ngày hết hạn bảo hiểm</label>
                <input type="date" value={editInsExpiry} onChange={(e) => setEditInsExpiry(e.target.value)} className="w-full px-3 py-2 border border-slate-300 rounded-lg" />
              </div>
            </div>
            <div>
              <label className="block text-xs font-semibold text-slate-700 mb-1">Thông số kỹ thuật (JSON)</label>
              <textarea rows={3} value={editSpecs} onChange={(e) => setEditSpecs(e.target.value)} className="w-full px-3 py-2 font-mono text-xs border border-slate-300 rounded-lg" />
            </div>
            <label className="flex items-center gap-2 text-xs text-rose-700 font-semibold cursor-pointer">
              <input type="checkbox" checked={editSecret} onChange={(e) => setEditSecret(e.target.checked)} />
              Tài sản thuộc danh mục Bí mật Nhà nước (Ẩn tuyệt đối trên cổng Công khai BR-11)
            </label>
            <div className="flex justify-end gap-2 pt-3 border-t border-slate-100">
              <button type="button" onClick={() => setEditAsset(null)} className="px-4 py-2 text-xs font-semibold text-slate-600 bg-slate-100 rounded-lg cursor-pointer">Hủy</button>
              <button type="submit" className="px-4 py-2 text-xs font-semibold text-white bg-[#0B3D91] rounded-lg cursor-pointer">Lưu thay đổi</button>
            </div>
          </form>
        </Modal>
      )}
    </div>
  );
}
