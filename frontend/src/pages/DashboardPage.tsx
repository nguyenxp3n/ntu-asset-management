import { useCallback, useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  AlertTriangle,
  ArrowRight,
  BarChart3,
  BellRing,
  Building2,
  Calculator,
  FileDown,
  FileSpreadsheet,
  Landmark,
  Layers,
  ShieldCheck,
  TrendingDown,
  TrendingUp,
} from 'lucide-react';
import { api, extractApiError } from '../lib/api';
import {
  ASSET_STATUS_VI,
  DELEGATION_SCOPE_VI,
  FUNDING_SOURCE_VI,
  viEnum,
} from '../lib/viLabels';
import { useAuth } from '../context/AuthContext';
import { ROLE_LABELS } from '../types/api';

interface BreakdownItem {
  key: string;
  label: string;
  count: number;
  originalCost: number;
  remainingValue: number;
}

interface QuarterlyVariation {
  quarter: number;
  quarterLabel: string;
  newAssetsCount: number;
  newAssetsValue: number;
  transfersCompletedCount: number;
  disposalsCompletedCount: number;
  disposalProceeds: number;
  maintenanceCount: number;
  maintenanceCost: number;
  contractsCount: number;
  exploitationNetRevenue: number;
}

interface DashboardOverview {
  year: number;
  selectedQuarter?: number | null;
  totalAssets: number;
  inUseAssets: number;
  inStockAssets: number;
  underMaintenanceAssets: number;
  leasedAssets: number;
  disposedOrWrittenOffAssets: number;
  pendingValuationAssets: number;
  stateSecretAssets: number;
  totalUnits: number;
  independentUnits: number;
  totalLocations: number;
  totalUsers: number;
  totalOriginalCost: number;
  totalAccumulatedDepreciation: number;
  totalRemainingValue: number;
  totalMaintenanceCost: number;
  totalExploitationNetRevenue: number;
  byUnit: BreakdownItem[];
  byStatus: BreakdownItem[];
  byAssetClass: BreakdownItem[];
  byFundingSource: BreakdownItem[];
  quarterlyVariations: QuarterlyVariation[];
}

interface SmartAlertItem {
  alertCode: string;
  severity: 'HIGH' | 'MEDIUM' | 'LOW';
  title: string;
  description: string;
  recommendedAction: string;
  actionRoute: string;
  entityCode: string;
  entityName: string;
  unitName?: string | null;
  dueDate?: string | null;
}

interface SmartAlertsResponse {
  totalAlerts: number;
  alert01IdleCount: number;
  alert02IneffectiveRepairCount: number;
  alert03MaintenanceDueCount: number;
  alert04ExpiringCount: number;
  alerts: SmartAlertItem[];
}

const fmtVnd = (n: number) => `${new Intl.NumberFormat('vi-VN').format(Math.round(n))} ₫`;

const fmtShortVnd = (n: number) => {
  if (n >= 1_000_000_000) return `${(n / 1_000_000_000).toFixed(2)} tỷ ₫`;
  if (n >= 1_000_000) return `${(n / 1_000_000).toFixed(1)} tr ₫`;
  return fmtVnd(n);
};

const CURRENT_YEAR = new Date().getFullYear();
const YEAR_OPTIONS = [CURRENT_YEAR - 1, CURRENT_YEAR, CURRENT_YEAR + 1, CURRENT_YEAR + 2];

export function DashboardPage() {
  const { user, hasRole } = useAuth();
  const canRunDepreciation = hasRole('FINANCE_STAFF', 'INFRA_IT_ADMIN', 'RECTOR');
  const canExportReports = hasRole('INFRA_IT_ADMIN', 'RECTOR', 'FINANCE_STAFF', 'AUDITOR');

  const [year, setYear] = useState(CURRENT_YEAR);
  const [quarter, setQuarter] = useState<string>('');
  const [overview, setOverview] = useState<DashboardOverview | null>(null);
  const [alerts, setAlerts] = useState<SmartAlertsResponse | null>(null);
  const [alertFilter, setAlertFilter] = useState<string>('ALL');
  const [loading, setLoading] = useState(true);
  const [runningDep, setRunningDep] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);

  const fetchDashboard = useCallback(async () => {
    const qParam = quarter ? `&quarter=${quarter}` : '';
    const [ovRes, alRes] = await Promise.all([
      api.get<DashboardOverview>(`/dashboard/overview?year=${year}${qParam}`),
      api.get<SmartAlertsResponse>('/dashboard/alerts'),
    ]);
    return { overview: ovRes.data, alerts: alRes.data };
  }, [year, quarter]);

  const loadDashboard = async () => {
    setLoading(true);
    setError(null);
    try {
      const data = await fetchDashboard();
      setOverview(data.overview);
      setAlerts(data.alerts);
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    let active = true;
    fetchDashboard()
      .then((data) => {
        if (!active) return;
        setOverview(data.overview);
        setAlerts(data.alerts);
        setError(null);
      })
      .catch((err) => {
        if (active) setError(extractApiError(err));
      })
      .finally(() => {
        if (active) setLoading(false);
      });
    return () => {
      active = false;
    };
  }, [fetchDashboard]);

  const handleRunDepreciation = async () => {
    const monthsRaw = window.prompt(
      'Nhập số tháng trích hao mòn / khấu hao kỳ này (VD: 3 cho 1 Quý, 12 cho cả Năm — Điều 13.4 QĐ 686):',
      '3'
    );
    if (!monthsRaw) return;
    const months = Number(monthsRaw);
    if (!Number.isInteger(months) || months < 1 || months > 12) {
      setError('Số tháng phải là số nguyên từ 1 đến 12.');
      return;
    }
    const periodLabel = quarter ? `Khấu hao Quý ${quarter}/${year}` : `Khấu hao ${months} tháng năm ${year}`;
    setRunningDep(true);
    setError(null);
    setNotice(null);
    try {
      const { data } = await api.post('/depreciation/run', { months, periodLabel });
      setNotice(
        `Đã trích khấu hao thành công (${data.periodLabel}): xử lý ${data.processedAssetsCount} tài sản (bỏ qua ${data.skippedAssetsCount} TS hiện vật/chờ định giá/trong kho), tổng giá trị hao mòn ${fmtVnd(data.totalDepreciatedAmount)}.`
      );
      await loadDashboard();
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setRunningDep(false);
    }
  };

  const handleDownloadReport = async (type: 'excel' | 'pdf') => {
    setError(null);
    try {
      const qParam = quarter ? `&quarter=${quarter}` : '';
      const endpoint =
        type === 'excel'
          ? `/exports/excel/quarterly-report?year=${year}${qParam}`
          : `/exports/pdf/party-report?year=${year}${qParam}`;
      const res = await api.get(endpoint, { responseType: 'blob' });
      const suffix = quarter ? `Q${quarter}_${year}` : `${year}`;
      const filename =
        type === 'excel'
          ? `NTU_BaoCaoBienDong_${suffix}.xlsx`
          : `NTU_BaoCaoGiaiTrinh_DangUy_${suffix}.pdf`;
      const url = window.URL.createObjectURL(new Blob([res.data]));
      const a = document.createElement('a');
      a.href = url;
      a.download = filename;
      a.click();
      window.URL.revokeObjectURL(url);
    } catch (err) {
      setError(extractApiError(err));
    }
  };

  const filteredAlerts =
    alerts?.alerts.filter((a) => (alertFilter === 'ALL' ? true : a.alertCode === alertFilter)) ?? [];

  const depPercent =
    overview && overview.totalOriginalCost > 0
      ? Math.round((overview.totalAccumulatedDepreciation / overview.totalOriginalCost) * 1000) / 10
      : 0;

  const maxUnitCost = Math.max(1, ...(overview?.byUnit.map((u) => u.originalCost) ?? [1]));

  return (
    <div className="space-y-6">
      {/* Executive Header & Report Controls */}
      <div className="bg-white rounded-2xl border border-slate-200 p-5 lg:p-6 shadow-xs space-y-4">
        <div className="flex flex-col xl:flex-row xl:items-center justify-between gap-4">
          <div>
            <div className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-blue-50 text-[#0B3D91] text-xs font-semibold mb-2">
              <ShieldCheck className="w-3.5 h-3.5" />
              Hệ thống Điều hành Tài sản công NTU · Chuẩn Quyết định 686/QĐ-ĐHNT (11/05/2026)
            </div>
            <h1 className="text-2xl font-bold text-slate-900">Tổng quan Điều hành & Cảnh báo Thông minh</h1>
            <p className="text-sm text-slate-500 mt-1">
              Xin chào <strong>{user?.fullName}</strong> ({user?.employeeCode}) · {user?.unitName}
              {user?.isIndependentAccounting && (
                <span className="ml-2 inline-flex items-center whitespace-nowrap px-2 py-0.5 text-[11px] font-semibold bg-teal-50 text-teal-700 border border-teal-200 rounded-full">
                  Đơn vị hạch toán độc lập (Điều 10.3.b)
                </span>
              )}
            </p>
          </div>

          <div className="flex flex-wrap items-center gap-2">
            <select
              value={year}
              onChange={(e) => setYear(Number(e.target.value))}
              className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-lg bg-white"
            >
              {YEAR_OPTIONS.map((y) => (
                <option key={y} value={y}>
                  Năm {y}
                </option>
              ))}
            </select>
            <select
              value={quarter}
              onChange={(e) => setQuarter(e.target.value)}
              className="px-3 py-2 text-xs font-semibold border border-slate-300 rounded-lg bg-white"
            >
              <option value="">Cả năm (Q1–Q4)</option>
              <option value="1">Quý 1</option>
              <option value="2">Quý 2</option>
              <option value="3">Quý 3</option>
              <option value="4">Quý 4</option>
            </select>

            {canRunDepreciation && (
              <button
                onClick={() => void handleRunDepreciation()}
                disabled={runningDep}
                className="px-3 py-2 text-xs font-semibold bg-amber-600 hover:bg-amber-700 text-white rounded-lg inline-flex items-center gap-1.5 cursor-pointer disabled:opacity-50"
              >
                <Calculator className="w-4 h-4" />
                {runningDep ? 'Đang trích...' : 'Chạy khấu hao (Đ.13.4)'}
              </button>
            )}

            {canExportReports && (
              <>
                <button
                  onClick={() => void handleDownloadReport('excel')}
                  className="px-3 py-2 text-xs font-semibold bg-emerald-600 hover:bg-emerald-700 text-white rounded-lg inline-flex items-center gap-1.5 cursor-pointer"
                >
                  <FileSpreadsheet className="w-4 h-4" />
                  Excel Biến động Quý
                </button>
                <button
                  onClick={() => void handleDownloadReport('pdf')}
                  className="px-3 py-2 text-xs font-semibold bg-[#0B3D91] hover:bg-[#072A66] text-white rounded-lg inline-flex items-center gap-1.5 cursor-pointer"
                >
                  <FileDown className="w-4 h-4" />
                  PDF Báo cáo Đảng ủy
                </button>
              </>
            )}
          </div>
        </div>

        <div className="flex flex-wrap gap-1.5">
          {user?.activeRoles.map((r) => (
            <span key={r} className={`inline-flex items-center whitespace-nowrap px-2.5 py-0.5 text-[11px] font-semibold rounded-full border ${ROLE_LABELS[r]?.color}`}>
              {ROLE_LABELS[r]?.label}
            </span>
          ))}
        </div>

        {user && user.activeDelegations.length > 0 && (
          <div className="p-3 rounded-xl bg-purple-50 border border-purple-200 text-xs text-purple-900">
            <strong>Đang nhận ủy quyền phê duyệt (BR-16):</strong>{' '}
            {user.activeDelegations.map((d) => (
              <span key={d.id} className="inline-block mr-3">
                Từ <strong>{d.delegatorName}</strong> — Phạm vi: <strong>{viEnum(d.scope, DELEGATION_SCOPE_VI)}</strong>{' '}
                {d.decisionRefNo ? `(Số ${d.decisionRefNo})` : ''} đến {new Date(d.validTo).toLocaleDateString('vi-VN')}
              </span>
            ))}
          </div>
        )}
      </div>

      {error && <div className="p-3 rounded-lg bg-rose-50 border border-rose-200 text-rose-700 text-sm">{error}</div>}
      {notice && <div className="p-3 rounded-lg bg-emerald-50 border border-emerald-200 text-emerald-800 text-sm">{notice}</div>}

      {loading && !overview ? (
        <div className="bg-white rounded-xl border border-slate-200 p-10 text-center text-sm text-slate-400">
          Đang tổng hợp dữ liệu phân tích trực tiếp từ PostgreSQL...
        </div>
      ) : overview ? (
        <>
          {/* KPI Row */}
          <div className="grid grid-cols-1 sm:grid-cols-2 xl:grid-cols-4 gap-4">
            <div className="bg-white rounded-xl border border-slate-200 p-5">
              <div className="flex items-center justify-between text-xs font-semibold text-slate-500">
                <span>Tổng tài sản công quản lý</span>
                <Layers className="w-4 h-4 text-[#0B3D91]" />
              </div>
              <div className="text-2xl font-bold text-slate-900 mt-2">{overview.totalAssets} tài sản</div>
              <div className="text-xs text-slate-500 mt-1 flex flex-wrap gap-x-2">
                <span className="text-emerald-700 font-semibold">{overview.inUseAssets} đang dùng</span>
                <span>· {overview.inStockAssets} trong kho</span>
                <span>· {overview.stateSecretAssets} bí mật NN</span>
              </div>
            </div>

            <div className="bg-white rounded-xl border border-slate-200 p-5">
              <div className="flex items-center justify-between text-xs font-semibold text-slate-500">
                <span>Tổng Nguyên giá</span>
                <Landmark className="w-4 h-4 text-teal-600" />
              </div>
              <div className="text-2xl font-bold text-[#0B3D91] mt-2">{fmtShortVnd(overview.totalOriginalCost)}</div>
              <div className="text-xs text-slate-500 mt-1 font-mono">{fmtVnd(overview.totalOriginalCost)}</div>
            </div>

            <div className="bg-white rounded-xl border border-slate-200 p-5">
              <div className="flex items-center justify-between text-xs font-semibold text-slate-500">
                <span>Giá trị còn lại & Hao mòn</span>
                <TrendingDown className="w-4 h-4 text-amber-600" />
              </div>
              <div className="text-2xl font-bold text-slate-900 mt-2">{fmtShortVnd(overview.totalRemainingValue)}</div>
              <div className="text-xs text-slate-500 mt-1">
                Hao mòn lũy kế: <strong className="text-amber-700">{depPercent}%</strong> ({fmtShortVnd(overview.totalAccumulatedDepreciation)})
              </div>
            </div>

            <div className="bg-white rounded-xl border border-slate-200 p-5">
              <div className="flex items-center justify-between text-xs font-semibold text-slate-500">
                <span>Khai thác thuần & Cơ sở vật chất</span>
                <TrendingUp className="w-4 h-4 text-emerald-600" />
              </div>
              <div className="text-2xl font-bold text-emerald-700 mt-2">{fmtShortVnd(overview.totalExploitationNetRevenue)}</div>
              <div className="text-xs text-slate-500 mt-1">
                {overview.totalUnits} đơn vị · {overview.totalLocations} khu/phòng · {overview.totalUsers} tài khoản
              </div>
            </div>
          </div>

          {/* 4 Smart Alerts Center (ALERT-01 -> ALERT-04) */}
          {alerts && (
            <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
              <div className="flex flex-col lg:flex-row lg:items-center justify-between gap-3">
                <div>
                  <h2 className="text-base font-bold text-slate-900 flex items-center gap-2">
                    <BellRing className="w-5 h-5 text-rose-600" />
                    Trung tâm 4 Cảnh báo Thông minh (QĐ 686/QĐ-ĐHNT) — {alerts.totalAlerts} cảnh báo
                  </h2>
                  <p className="text-xs text-slate-500 mt-0.5">
                    Tự động phát hiện tài sản nhàn rỗi, sửa chữa không hiệu quả, đến hạn bảo dưỡng/PCCC và hợp đồng/vật tư sắp hết hạn.
                  </p>
                </div>

                <div className="flex flex-wrap gap-1.5 text-xs">
                  {[
                    { code: 'ALL', label: `Tất cả (${alerts.totalAlerts})` },
                    { code: 'ALERT-01', label: `ALERT-01 Nhàn rỗi (${alerts.alert01IdleCount})` },
                    { code: 'ALERT-02', label: `ALERT-02 Sửa kém HQ (${alerts.alert02IneffectiveRepairCount})` },
                    { code: 'ALERT-03', label: `ALERT-03 Hạn bảo trì (${alerts.alert03MaintenanceDueCount})` },
                    { code: 'ALERT-04', label: `ALERT-04 Sắp hết hạn (${alerts.alert04ExpiringCount})` },
                  ].map((f) => (
                    <button
                      key={f.code}
                      onClick={() => setAlertFilter(f.code)}
                      className={`px-2.5 py-1.5 font-semibold rounded-lg border cursor-pointer ${
                        alertFilter === f.code
                          ? 'bg-[#0B3D91] text-white border-[#0B3D91]'
                          : 'bg-white text-slate-700 border-slate-300 hover:bg-slate-50'
                      }`}
                    >
                      {f.label}
                    </button>
                  ))}
                </div>
              </div>

              {filteredAlerts.length === 0 ? (
                <div className="p-6 text-center text-xs text-emerald-700 bg-emerald-50/70 rounded-xl border border-emerald-200">
                  Không có cảnh báo rủi ro nào trong nhóm đã chọn.
                </div>
              ) : (
                <div className="grid grid-cols-1 md:grid-cols-2 gap-3 max-h-96 overflow-y-auto pr-1">
                  {filteredAlerts.map((a, idx) => (
                    <div
                      key={`${a.alertCode}-${a.entityCode}-${idx}`}
                      className={`p-3.5 rounded-xl border space-y-1.5 ${
                        a.severity === 'HIGH'
                          ? 'bg-rose-50/60 border-rose-200'
                          : a.severity === 'MEDIUM'
                          ? 'bg-amber-50/60 border-amber-200'
                          : 'bg-slate-50 border-slate-200'
                      }`}
                    >
                      <div className="flex items-center justify-between gap-2 text-xs">
                        <div className="flex items-center gap-1.5">
                          <AlertTriangle
                            className={`w-3.5 h-3.5 ${
                              a.severity === 'HIGH' ? 'text-rose-600' : a.severity === 'MEDIUM' ? 'text-amber-600' : 'text-slate-500'
                            }`}
                          />
                          <span className="font-mono font-bold text-[#0B3D91]">{a.alertCode}</span>
                          <span className="font-mono text-slate-600">· {a.entityCode}</span>
                        </div>
                        <span
                          className={`px-2 py-0.5 text-[10px] font-bold rounded-full ${
                            a.severity === 'HIGH'
                              ? 'bg-rose-100 text-rose-800'
                              : a.severity === 'MEDIUM'
                              ? 'bg-amber-100 text-amber-800'
                              : 'bg-slate-200 text-slate-700'
                          }`}
                        >
                          {a.severity === 'HIGH' ? 'ƯU TIÊN CAO' : a.severity === 'MEDIUM' ? 'CẦN THEO DÕI' : 'THÔNG TIN'}
                        </span>
                      </div>
                      <div className="font-semibold text-xs text-slate-900">{a.title} — {a.entityName}</div>
                      <div className="text-xs text-slate-600">{a.description}</div>
                      <div className="flex items-center justify-between gap-2 pt-1 text-[11px]">
                        <span className="text-slate-500"><strong>Gợi ý:</strong> {a.recommendedAction}</span>
                        <Link
                          to={a.actionRoute}
                          className="shrink-0 font-semibold text-[#0B3D91] hover:underline inline-flex items-center gap-0.5"
                        >
                          Xử lý <ArrowRight className="w-3 h-3" />
                        </Link>
                      </div>
                    </div>
                  ))}
                </div>
              )}
            </div>
          )}

          {/* Breakdown Charts: By Unit + By Status & Funding */}
          <div className="grid grid-cols-1 lg:grid-cols-2 gap-5">
            <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
              <h2 className="text-base font-bold text-slate-900 flex items-center gap-2">
                <Building2 className="w-4 h-4 text-[#0B3D91]" />
                Phân bổ Tài sản & Nguyên giá theo Đơn vị
              </h2>
              <div className="space-y-3">
                {overview.byUnit.map((u) => {
                  const pct = Math.max(4, Math.round((u.originalCost / maxUnitCost) * 100));
                  return (
                    <div key={u.key} className="space-y-1">
                      <div className="flex items-center justify-between text-xs">
                        <span className="font-medium text-slate-800 truncate pr-2">
                          <span className="font-mono font-bold text-[#0B3D91]">{u.key}</span> — {u.label} ({u.count} TS)
                        </span>
                        <span className="font-mono font-semibold text-slate-700 shrink-0">{fmtShortVnd(u.originalCost)}</span>
                      </div>
                      <div className="w-full h-2 bg-slate-100 rounded-full overflow-hidden">
                        <div className="h-full bg-[#0B3D91] rounded-full" style={{ width: `${pct}%` }} />
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>

            <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-4">
              <h2 className="text-base font-bold text-slate-900 flex items-center gap-2">
                <BarChart3 className="w-4 h-4 text-teal-600" />
                Cơ cấu theo Trạng thái & Nguồn hình thành (Điều 7.2)
              </h2>
              <div className="grid grid-cols-1 sm:grid-cols-2 gap-4">
                <div className="space-y-2">
                  <div className="text-xs font-bold text-slate-500 uppercase">Theo trạng thái vòng đời</div>
                  {overview.byStatus.map((s) => (
                    <div key={s.key} className="flex items-center justify-between text-xs p-2 rounded-lg bg-slate-50">
                      <span className="font-medium text-slate-700">{viEnum(s.key, ASSET_STATUS_VI)}</span>
                      <span className="font-mono font-bold text-[#0B3D91]">{s.count} TS</span>
                    </div>
                  ))}
                </div>
                <div className="space-y-2">
                  <div className="text-xs font-bold text-slate-500 uppercase">Theo nguồn hình thành</div>
                  {overview.byFundingSource.map((f) => (
                    <div key={f.key} className="p-2 rounded-lg bg-slate-50 text-xs">
                      <div className="flex items-center justify-between">
                        <span className="font-medium text-slate-700">{viEnum(f.key, FUNDING_SOURCE_VI)}</span>
                        <span className="font-bold text-teal-700">{f.count} TS</span>
                      </div>
                      <div className="text-[11px] font-mono text-slate-500 mt-0.5">{fmtVnd(f.originalCost)}</div>
                    </div>
                  ))}
                </div>
              </div>
            </div>
          </div>

          {/* Quarterly Variation Table (Q1-Q4 — Điều 13.5) */}
          <div className="bg-white rounded-2xl border border-slate-200 p-5 space-y-3">
            <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-2">
              <div>
                <h2 className="text-base font-bold text-slate-900">
                  Báo cáo Biến động Tài sản công Hằng Quý — Năm {overview.year} (Điều 13.5 QĐ 686)
                </h2>
                <p className="text-xs text-slate-500">
                  Phục vụ tổng hợp định kỳ của Phòng Tài chính, Phòng HT&CNTT trình Ban Giám hiệu & Đảng ủy Trường.
                </p>
              </div>
            </div>
            <div className="overflow-x-auto border border-slate-200 rounded-xl">
              <table className="w-full text-xs text-left">
                <thead className="bg-slate-50 border-b text-slate-600 uppercase">
                  <tr>
                    <th className="px-3.5 py-2.5">Kỳ báo cáo</th>
                    <th className="px-3.5 py-2.5 text-right">Ghi tăng (SL)</th>
                    <th className="px-3.5 py-2.5 text-right">Giá trị tăng</th>
                    <th className="px-3.5 py-2.5 text-right">Điều chuyển</th>
                    <th className="px-3.5 py-2.5 text-right">Thanh lý</th>
                    <th className="px-3.5 py-2.5 text-right">Phiếu bảo trì</th>
                    <th className="px-3.5 py-2.5 text-right">Chi phí bảo trì</th>
                    <th className="px-3.5 py-2.5 text-right">DT thuần khai thác</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-slate-100">
                  {overview.quarterlyVariations
                    .filter((q) => !quarter || q.quarter === Number(quarter))
                    .map((q) => (
                      <tr key={q.quarter} className="hover:bg-slate-50">
                        <td className="px-3.5 py-2.5 font-bold text-[#0B3D91] whitespace-nowrap">{q.quarterLabel}</td>
                        <td className="px-3.5 py-2.5 text-right font-semibold whitespace-nowrap tabular-nums">{q.newAssetsCount}</td>
                        <td className="px-3.5 py-2.5 text-right font-mono whitespace-nowrap tabular-nums">{fmtVnd(q.newAssetsValue)}</td>
                        <td className="px-3.5 py-2.5 text-right font-semibold whitespace-nowrap tabular-nums">{q.transfersCompletedCount}</td>
                        <td className="px-3.5 py-2.5 text-right font-semibold whitespace-nowrap tabular-nums">{q.disposalsCompletedCount}</td>
                        <td className="px-3.5 py-2.5 text-right whitespace-nowrap tabular-nums">{q.maintenanceCount}</td>
                        <td className="px-3.5 py-2.5 text-right font-mono whitespace-nowrap tabular-nums">{fmtVnd(q.maintenanceCost)}</td>
                        <td className="px-3.5 py-2.5 text-right font-mono font-semibold text-emerald-700 whitespace-nowrap tabular-nums">{fmtVnd(q.exploitationNetRevenue)}</td>
                      </tr>
                    ))}
                </tbody>
              </table>
            </div>
          </div>
        </>
      ) : null}
    </div>
  );
}
