export type SystemRole =
  | 'RECTOR'
  | 'INFRA_IT_ADMIN'
  | 'FINANCE_STAFF'
  | 'LAB_COORD'
  | 'UNIT_MANAGER'
  | 'ASSET_TECHNICIAN'
  | 'STAFF'
  | 'GATE_SECURITY'
  | 'AUDITOR';

export const ROLE_LABELS: Record<SystemRole, { label: string; short: string; color: string }> = {
  INFRA_IT_ADMIN: { label: 'Phòng HT&CNTT (Quản trị)', short: 'Quản trị HT&CNTT', color: 'bg-blue-100 text-blue-800 border-blue-200' },
  RECTOR: { label: 'Ban Giám hiệu (Hiệu trưởng)', short: 'Ban Giám hiệu', color: 'bg-purple-100 text-purple-800 border-purple-200' },
  FINANCE_STAFF: { label: 'Phòng Tài chính (Kế toán TS)', short: 'Phòng Tài chính', color: 'bg-emerald-100 text-emerald-800 border-emerald-200' },
  LAB_COORD: { label: 'TT NC&PT Công nghệ cao', short: 'Điều phối Lab', color: 'bg-cyan-100 text-cyan-800 border-cyan-200' },
  UNIT_MANAGER: { label: 'Trưởng đơn vị (Khoa/Phòng)', short: 'Trưởng đơn vị', color: 'bg-amber-100 text-amber-800 border-amber-200' },
  ASSET_TECHNICIAN: { label: 'Cán bộ / KTV quản lý & vận hành TS', short: 'KTV quản lý TS', color: 'bg-teal-100 text-teal-800 border-teal-200' },
  STAFF: { label: 'Viên chức / Giảng viên', short: 'Viên chức/GV', color: 'bg-slate-100 text-slate-700 border-slate-200' },
  GATE_SECURITY: { label: 'Văn phòng Trường (Kiểm soát cổng)', short: 'Kiểm soát cổng', color: 'bg-orange-100 text-orange-800 border-orange-200' },
  AUDITOR: { label: 'Tổ kiểm tra / Thanh tra nội bộ', short: 'Thanh tra', color: 'bg-rose-100 text-rose-800 border-rose-200' },
};

export const ALL_ROLES: SystemRole[] = [
  'INFRA_IT_ADMIN',
  'RECTOR',
  'FINANCE_STAFF',
  'LAB_COORD',
  'UNIT_MANAGER',
  'ASSET_TECHNICIAN',
  'STAFF',
  'GATE_SECURITY',
  'AUDITOR',
];

export interface ActiveDelegation {
  id: string;
  delegatorId: string;
  delegatorName: string;
  scope: string;
  decisionRefNo?: string;
  validFrom: string;
  validTo: string;
}

export interface UserProfile {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string;
  unitId: string;
  unitCode: string;
  unitName: string;
  isIndependentAccounting: boolean;
  mustChangePassword: boolean;
  activeRoles: SystemRole[];
  activeDelegations: ActiveDelegation[];
}

export interface LoginResponse {
  accessToken: string;
  refreshToken: string | null;
  requirePasswordChange: boolean;
  user: UserProfile;
}

export interface UserRoleItem {
  id: string;
  roleCode: SystemRole;
  validFrom?: string | null;
  validTo?: string | null;
  isCurrentlyValid: boolean;
}

export interface AdminUser {
  id: string;
  employeeCode: string;
  fullName: string;
  email: string;
  unitId: string;
  unitCode: string;
  unitName: string;
  isActive: boolean;
  mustChangePassword: boolean;
  lastLoginAt?: string | null;
  createdAt: string;
  roles: UserRoleItem[];
}

export interface CreateUserResult {
  user: AdminUser;
  plainInitialPassword: string;
}

export interface ResetPasswordResult {
  userId: string;
  employeeCode: string;
  plainNewPassword: string;
}

export interface BulkImportUsersResult {
  totalRows: number;
  createdCount: number;
  failedCount: number;
  errors: { rowNumber: number; employeeCode: string; error: string }[];
  createdCredentials: { employeeCode: string; fullName: string; temporaryPassword: string }[];
}

export interface OrganizationUnit {
  id: string;
  code: string;
  name: string;
  parentUnitId?: string | null;
  parentUnitName?: string | null;
  level: 'UNIVERSITY' | 'AFFILIATED_UNIT' | 'SUB_UNIT';
  isIndependentAccounting: boolean;
  isActive: boolean;
  userCount: number;
  locationCount: number;
}

export interface LocationItem {
  id: string;
  code: string;
  name: string;
  unitId: string;
  unitName: string;
  parentLocationId?: string | null;
  parentLocationName?: string | null;
  locationType: 'CAMPUS' | 'BUILDING' | 'FLOOR' | 'ROOM' | 'LAB' | 'WAREHOUSE';
  isSharedFacility: boolean;
  isActive: boolean;
  custodianUserId?: string | null;
  custodianUserName?: string | null;
}

export interface OrgUnitDetailResponse {
  unit: OrganizationUnit;
  assetCount: number;
  childUnits: OrganizationUnit[];
  locations: LocationItem[];
}

export interface LocationDetailResponse {
  location: LocationItem;
  childRooms: LocationItem[];
  assets: { id: string; assetCode: string; name: string; status: AssetStatus; originalCost: number }[];
}

export interface DelegationItem {
  id: string;
  delegatorId: string;
  delegatorCode: string;
  delegatorName: string;
  delegateId: string;
  delegateCode: string;
  delegateName: string;
  scope: string;
  decisionRefNo?: string | null;
  validFrom: string;
  validTo: string;
  isRevoked: boolean;
  isCurrentlyActive: boolean;
}

export interface AuditLogItem {
  id: string;
  entityName: string;
  entityId: string;
  action: string;
  actorId: string;
  actorCode: string;
  actorName: string;
  actedAsDelegateForId?: string | null;
  documentRefNo?: string | null;
  beforeJson?: string | null;
  afterJson?: string | null;
  occurredAt: string;
}

// === Phase 3 Types ===
export type AssetStatus =
  | 'IN_STOCK'
  | 'IN_USE'
  | 'UNDER_MAINTENANCE'
  | 'LEASED_OR_JV'
  | 'RECLAIMED'
  | 'PENDING_DISPOSAL'
  | 'LIQUIDATED'
  | 'DESTROYED'
  | 'LOST_OR_DAMAGED'
  | 'WRITTEN_OFF';

export type AssetClass = 'TANGIBLE' | 'INTANGIBLE' | 'CONSUMABLE' | 'NATURAL_RESOURCE';
export type FundingSource = 'STATE_ASSIGNED' | 'INVESTMENT_PURCHASE' | 'SPONSORSHIP_DONATION_JV' | 'SCIENCE_TECH_PROJECT';
export type UsagePurpose = 'DIRECT_MISSION' | 'AUXILIARY_SUPPORT' | 'COMMERCIAL_LEASE_JV';

export const ASSET_STATUS_LABELS: Record<AssetStatus, { label: string; color: string }> = {
  IN_STOCK: { label: 'Trong kho', color: 'bg-sky-50 text-sky-700 border-sky-200' },
  IN_USE: { label: 'Đang sử dụng', color: 'bg-emerald-50 text-emerald-700 border-emerald-200' },
  UNDER_MAINTENANCE: { label: 'Đang bảo trì', color: 'bg-amber-50 text-amber-700 border-amber-200' },
  LEASED_OR_JV: { label: 'Đang cho thuê/LK', color: 'bg-purple-50 text-purple-700 border-purple-200' },
  RECLAIMED: { label: 'Đã thu hồi', color: 'bg-orange-50 text-orange-700 border-orange-200' },
  PENDING_DISPOSAL: { label: 'Chờ thanh lý', color: 'bg-rose-50 text-rose-700 border-rose-200' },
  LIQUIDATED: { label: 'Đã thanh lý', color: 'bg-slate-100 text-slate-500 border-slate-200' },
  DESTROYED: { label: 'Đã tiêu hủy', color: 'bg-slate-100 text-slate-500 border-slate-200' },
  LOST_OR_DAMAGED: { label: 'Báo mất/Hủy hoại', color: 'bg-red-100 text-red-800 border-red-200' },
  WRITTEN_OFF: { label: 'Đã ghi giảm', color: 'bg-slate-200 text-slate-600 border-slate-300' },
};

export const FUNDING_LABELS: Record<FundingSource, string> = {
  STATE_ASSIGNED: 'Nhà nước giao',
  INVESTMENT_PURCHASE: 'Đầu tư / Mua sắm NSNN & Quỹ',
  SPONSORSHIP_DONATION_JV: 'Viện trợ / Tài trợ / Biếu tặng',
  SCIENCE_TECH_PROJECT: 'Nhiệm vụ KH&CN (Đề tài NCKH)',
};

export interface AssetCategory {
  id: string;
  code: string;
  name: string;
  assetClass: AssetClass;
  isBuildingOrFacility: boolean;
  defaultDepreciationRate: number;
  defaultUsefulLifeMonths: number;
  specSchemaJson: string;
}

export interface QuotaStandard {
  id: string;
  code: string;
  name: string;
  quotaCategory: string;
  assetCategoryId: string;
  assetCategoryName: string;
  maxQuantityPerUnit: number;
  maxUnitPrice: number;
  approvalStatus: string;
}

export interface AssetModel {
  id: string;
  code: string;
  name: string;
  categoryId: string;
  categoryName: string;
  assetClass: AssetClass;
  isBuildingOrFacility: boolean;
  manufacturer: string;
  maintenanceIntervalDays?: number | null;
  defaultSpecsJson: string;
}

export interface AssetItem {
  id: string;
  assetCode: string;
  qrCode: string;
  name: string;
  modelId: string;
  modelCode: string;
  modelName: string;
  categoryId: string;
  categoryName: string;
  isBuildingOrFacility: boolean;
  assetClass: AssetClass;
  status: AssetStatus;
  fundingSource: FundingSource;
  usagePurpose: UsagePurpose;
  managingUnitId: string;
  managingUnitCode: string;
  managingUnitName: string;
  homeLocationId?: string | null;
  homeLocationName?: string | null;
  currentLocationId?: string | null;
  currentLocationName?: string | null;
  assignedUserId?: string | null;
  assignedUserName?: string | null;
  originalCost: number;
  depreciationRate: number;
  accumulatedDepreciation: number;
  remainingValue: number;
  putInUseDate?: string | null;
  nextMaintenanceDueDate?: string | null;
  insurancePolicyNo?: string | null;
  insuranceExpiry?: string | null;
  isStateSecret: boolean;
  isUnderLeaseOrJv: boolean;
  isPhysicalInventoryOnly: boolean;
  isPendingAccountingValuation: boolean;
  replacesAssetId?: string | null;
  customSpecsJson: string;
  createdAt: string;
  batchCode?: string | null;
  instanceNo?: number;
  batchTotalQuantity?: number;
  receiptVoucherNo?: string | null;
  purchaseYear?: number | null;
  operatorUserId?: string | null;
  operatorUserName?: string | null;
}

export interface AssetBatchSummaryItem {
  batchCode: string;
  name: string;
  categoryId: string;
  categoryName: string;
  assetClass: AssetClass;
  receiptVoucherNo?: string | null;
  purchaseYear?: number | null;
  managingUnitId: string;
  managingUnitName: string;
  quantityInUnit: number;
  totalQuantityInBatch: number;
  unitPrice: number;
  totalValue: number;
  sampleAssetId: string;
}

export interface PagedAssetsResponse<T> {
  items: T[];
  totalCount: number;
  page: number;
  pageSize: number;
  totalPages: number;
  availableReceiptVouchers: string[];
  availablePurchaseYears: number[];
}

export interface CreateAssetBatchResult {
  batchCode: string;
  createdCount: number;
  firstAssetCode: string;
  lastAssetCode: string;
  assets: AssetItem[];
}

export interface AssetDocumentItem {
  id: string;
  docType: string;
  fileName: string;
  fileUrl: string;
  physicalArchiveUnitId: string;
  physicalArchiveUnitName: string;
  archiveLocationNote?: string | null;
  createdAt: string;
}

export interface AssetRevaluationItem {
  id: string;
  reason: string;
  oldOriginalCost: number;
  newOriginalCost: number;
  decisionNo: string;
  note?: string | null;
  approvedByName: string;
  revaluedAt: string;
}

export interface AssetDetailResponse {
  asset: AssetItem;
  documents: AssetDocumentItem[];
  revaluations: AssetRevaluationItem[];
}

export interface BulkImportAssetsResult {
  totalRows: number;
  createdCount: number;
  pendingValuationCount: number;
  failedCount: number;
  errors: { rowNumber: number; employeeCode: string; error: string }[];
}

export interface TransferMinuteItem {
  id: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  fromLocationName?: string | null;
  toLocationName?: string | null;
  toAssignedUserName?: string | null;
}

export interface UnitAssetManagerItem {
  userId: string;
  employeeCode: string;
  fullName: string;
  email: string;
  unitName: string;
  roleCode: string;
}

export interface AssignableUserItem {
  userId: string;
  employeeCode: string;
  fullName: string;
  unitId: string;
  unitName: string;
}

export interface TransferRequestItem {
  id: string;
  requestNo: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  scope: 'INTRA_UNIT' | 'INTER_UNIT';
  fromUnitId: string;
  fromUnitName: string;
  toUnitId: string;
  toUnitName: string;
  fromLocationId?: string | null;
  fromLocationName?: string | null;
  toLocationId?: string | null;
  toLocationName?: string | null;
  toAssignedUserId?: string | null;
  reason: string;
  paymentAmount: number;
  status: string;
  requestedByName: string;
  approvedById?: string | null;
  actedAsDelegateForId?: string | null;
  confirmedByHtId?: string | null;
  createdAt: string;
  completedAt?: string | null;
  minuteDate?: string | null;
  isUserAssignment?: boolean;
  isLocked?: boolean;
  signedMinuteFileName?: string | null;
  itemCount?: number;
  items?: TransferMinuteItem[];
}

export interface DisposalRequestItem {
  id: string;
  requestNo: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  assetOriginalCost: number;
  method: string;
  destroyTechnique: string;
  reason: string;
  requiresMoetApproval: boolean;
  proceedsAmount: number;
  expenseAmount: number;
  netSupplementAmount: number;
  decisionRefNo?: string | null;
  status: string;
  requestedByName: string;
  salvagedAssetId?: string | null;
  createdAt: string;
  completedAt?: string | null;
}

export interface ProcurementPlanItem {
  id: string;
  planCode: string;
  fiscalYear: number;
  unitId: string;
  unitName: string;
  budgetSource: string;
  title: string;
  totalEstimatedCost: number;
  exceedsQuotaWarning: boolean;
  quotaJustification?: string | null;
  status: string;
  lineItemsJson: string;
  createdByName: string;
  createdAt: string;
}

export interface ConsumableBatchItem {
  id: string;
  batchCode: string;
  name: string;
  categoryId: string;
  categoryName: string;
  unitId: string;
  unitName: string;
  isConsumedOnUse: boolean;
  quantityOnHand: number;
  measureUnit: string;
  expiryDate?: string | null;
  isExpired: boolean;
  unitPrice: number;
}

export interface SoftwareLicenseItem {
  id: string;
  code: string;
  name: string;
  vendor: string;
  licenseKeyMasked?: string | null;
  totalSeats: number;
  assignedSeats: number;
  expiryDate?: string | null;
  originalCost: number;
  managingUnitId: string;
  managingUnitName: string;
}

export interface ConsumableBatchDetailResponse {
  batch: ConsumableBatchItem;
  transactions: {
    id: string;
    txType: string;
    quantityDelta: number;
    actorName: string;
    reason: string;
    createdAt: string;
  }[];
}

export interface SoftwareLicenseDetailResponse {
  license: SoftwareLicenseItem;
  assignments: {
    id: string;
    assetId?: string | null;
    assetCode?: string | null;
    assetName?: string | null;
    userId?: string | null;
    userName?: string | null;
    assignedAt: string;
  }[];
}

export interface ExploitationContract {
  id: string;
  proposalNo: string;
  contractNo: string;
  assetId: string;
  assetCode: string;
  assetName: string;
  partnerName: string;
  leaseMethod: string;
  startDate: string;
  endDate: string;
  contractValue: number;
  lesseeAddedInvestmentValue: number;
  costDepreciation: number;
  costValuationAuction: number;
  costManagement: number;
  costOther: number;
  totalOperatingCosts: number;
  netRevenue: number;
  hasThreeRequiredDocs?: boolean;
  status: string;
}

export interface PublicUnitOption {
  id: string;
  code: string;
  name: string;
}
