// Bộ từ điển chuẩn hóa hiển thị 100% tiếng Việt có dấu cho toàn bộ hệ thống NTU (QĐ 686/QĐ-ĐHNT)

export const CKTS_COLUMN_LABELS: Record<string, string> = {
  MaTaiSan: 'Mã tài sản',
  TenTaiSan: 'Tên tài sản',
  DanhMuc: 'Danh mục',
  DonViQuanLy: 'Đơn vị quản lý',
  DonViSuDung: 'Đơn vị sử dụng',
  NguonHinhThanh: 'Nguồn hình thành',
  MucDichSuDung: 'Mục đích sử dụng',
  TrangThai: 'Trạng thái',
  NguyenGia: 'Nguyên giá',
  GiaTriConLai: 'Giá trị còn lại',
  SoHoSo: 'Số hồ sơ',
  HinhThucXuLy: 'Hình thức xử lý',
  TienThuXuLy: 'Tiền thu xử lý',
  ChiPhiXuLy: 'Chi phí xử lý',
  SoHopDong: 'Số hợp đồng',
  DoiTac: 'Đối tác khai thác',
  HinhThuc: 'Hình thức cho thuê',
  DoanhThu: 'Doanh thu hợp đồng',
  TongChiPhiHopLy: 'Tổng chi phí hợp lý',
  DoanhThuThuan: 'Doanh thu thuần',
};

export const WORKFLOW_STATUS_VI: Record<string, string> = {
  DRAFT: 'Bản nháp',
  PENDING_REVIEW: 'Chờ thẩm định',
  PENDING_APPROVAL: 'Chờ Hiệu trưởng duyệt',
  PENDING_MOET_APPROVAL: 'Chờ Bộ GD&ĐT duyệt',
  APPROVED: 'Đã phê duyệt',
  REJECTED: 'Từ chối',
  COMPLETED: 'Hoàn tất',
  CANCELLED: 'Đã hủy',
};

export const LOCATION_TYPE_VI: Record<string, string> = {
  CAMPUS: 'Cơ sở',
  BUILDING: 'Tòa nhà',
  FLOOR: 'Tầng',
  ROOM: 'Phòng học / Họp',
  LAB: 'Phòng Thí nghiệm / Lab',
  WAREHOUSE: 'Kho lưu trữ',
};

export const QUOTA_CATEGORY_VI: Record<string, string> = {
  GENERAL_EQUIPMENT: 'Thiết bị dùng chung (QĐ 15/2025)',
  EDU_SPECIALIZED_EQUIPMENT: 'Thiết bị chuyên dùng GD&ĐT',
  VEHICLE: 'Xe ô tô công',
  NTU_CUSTOM: 'Định mức nội bộ NTU',
};

export const DISPOSAL_METHOD_VI: Record<string, string> = {
  DEMOLISH_DESTROY: 'Phá dỡ / Hủy bỏ',
  SALE_AUCTION: 'Bán đấu giá',
  SALE_DIRECT: 'Bán trực tiếp',
  DESTROY_CONFIDENTIAL: 'Tiêu hủy (Bí mật NN / Môi trường)',
};

export const BUDGET_SOURCE_VI: Record<string, string> = {
  STATE_BUDGET: 'Ngân sách Nhà nước',
  TUITION_AND_FEES: 'Nguồn thu Học phí & Phí',
  CAREER_REVENUE: 'Nguồn thu hoạt động sự nghiệp',
  CAREER_DEV_FUND: 'Quỹ Phát triển HĐSN',
  REWARD_FUND: 'Quỹ Khen thưởng',
  WELFARE_FUND: 'Quỹ Phúc lợi',
  OTHER_LEGAL_FUND: 'Nguồn hợp pháp khác',
};

export const AUDIT_SESSION_STATUS_VI: Record<string, string> = {
  IN_PROGRESS: 'Đang kiểm kê',
  RECONCILING: 'Đang đối chiếu chênh lệch',
  CLOSED: 'Đã chốt sổ',
};

export const AUDIT_RESULT_VI: Record<string, string> = {
  PENDING: 'Chưa quét',
  MATCHED: 'Khớp sổ',
  WRONG_LOCATION: 'Sai vị trí',
  BROKEN: 'Hư hỏng',
  UNUSED: 'Không sử dụng',
  MISSING: 'Thiếu so với sổ',
  SURPLUS: 'Thừa ngoài sổ',
};

export const LEASE_METHOD_VI: Record<string, string> = {
  DIRECT_LEASE: 'Cho thuê trực tiếp',
  AUCTION: 'Đấu giá cho thuê',
};

export const USAGE_PURPOSE_VI: Record<string, string> = {
  DIRECT_MISSION: 'Phục vụ trực tiếp GD-ĐT / NCKH',
  AUXILIARY_SUPPORT: 'Hoạt động phụ trợ trực tiếp',
  COMMERCIAL_LEASE_JV: 'Khai thác / Cho thuê / Liên kết',
};

export const FUNDING_SOURCE_VI: Record<string, string> = {
  STATE_ASSIGNED: 'Nhà nước giao',
  INVESTMENT_PURCHASE: 'Đầu tư / Mua sắm NSNN & Quỹ',
  SPONSORSHIP_DONATION_JV: 'Viện trợ / Tài trợ / Biếu tặng',
  SCIENCE_TECH_PROJECT: 'Nhiệm vụ KH&CN (Đề tài NCKH)',
};

export const ASSET_STATUS_VI: Record<string, string> = {
  IN_STOCK: 'Trong kho',
  IN_USE: 'Đang sử dụng',
  UNDER_MAINTENANCE: 'Đang bảo trì',
  LEASED_OR_JV: 'Đang cho thuê / Liên kết',
  RECLAIMED: 'Đã thu hồi',
  PENDING_DISPOSAL: 'Chờ thanh lý',
  LIQUIDATED: 'Đã thanh lý',
  DESTROYED: 'Đã tiêu hủy',
  LOST_OR_DAMAGED: 'Báo mất / Hủy hoại',
  WRITTEN_OFF: 'Đã ghi giảm',
};

export const REVAL_REASON_VI: Record<string, string> = {
  AUDIT_REVALUATION: 'Kiểm kê đánh giá lại',
  UPGRADE_EXPANSION: 'Nâng cấp / Mở rộng tài sản',
  UNACCOUNTED_INITIAL_ASSET: 'Tài sản chưa hạch toán kế toán',
  SALE_OR_LIQUIDATION: 'Đánh giá lại để bán / thanh lý',
  SEVERE_DAMAGE: 'Hư hỏng nghiêm trọng',
  LEASE_OR_JV_COLLATERAL: 'Liên doanh, liên kết / Bảo đảm',
  OTHER: 'Trường hợp khác theo luật',
};

export const DOC_TYPE_VI: Record<string, string> = {
  INVOICE: 'Hóa đơn tài chính',
  CONTRACT: 'Hợp đồng mua sắm',
  HANDOVER_MINUTES: 'Biên bản bàn giao',
  DECISION: 'Quyết định phê duyệt',
  TECHNICAL_MANUAL: 'Tài liệu kỹ thuật',
};

export const FEEDBACK_STATUS_VI: Record<string, string> = {
  RECEIVED: 'Đã tiếp nhận',
  REVIEWING: 'Đang xem xét',
  RESPONDED: 'Đã phản hồi',
};

export const ASSET_CLASS_VI: Record<string, string> = {
  TANGIBLE: 'Tài sản hữu hình',
  INTANGIBLE: 'Tài sản vô hình / Phần mềm',
  CONSUMABLE: 'Vật tiêu hao',
  NATURAL_RESOURCE: 'Tài sản là tài nguyên',
};

export const MAINTENANCE_TYPE_VI: Record<string, string> = {
  REPAIR_01_BTBDSC: 'Sửa chữa đột xuất (01/BTBDSC)',
  PREVENTIVE_OEM: 'Bảo dưỡng định kỳ NSX',
  FIRE_SAFETY_CHECK: 'Kiểm định PCCC / An ninh',
  UPGRADE: 'Nâng cấp, chống xuống cấp',
};

export const INCIDENT_SEVERITY_VI: Record<string, string> = {
  DAMAGED: 'Hư hỏng bất thường',
  LOST: 'Bị mất tài sản',
  ABNORMAL_SIGN: 'Dấu hiệu bất thường / Mất an toàn',
  DESTROYED_DISASTER: 'Hủy hoại do thiên tai / hỏa hoạn',
};

export const DELEGATION_SCOPE_VI: Record<string, string> = {
  ALL: 'Toàn bộ mảng QL&SD Tài sản công',
  TRANSFER: 'Điều chuyển liên đơn vị',
  DISPOSAL: 'Thanh lý / Tiêu hủy (< 500 triệu)',
  PROCUREMENT: 'Kế hoạch mua sắm / bảo trì năm',
  AUDIT_ADJUSTMENT: 'Ghi tăng / giảm sau kiểm kê',
  EXPLOITATION: 'Đề án khai thác / Cho thuê',
};

export const ENTITY_NAME_VI: Record<string, string> = {
  System: 'Hệ thống',
  User: 'Tài khoản người dùng',
  OrganizationUnit: 'Đơn vị tổ chức',
  Location: 'Tòa nhà / Phòng',
  ApproverDelegation: 'Ủy quyền Ban Giám hiệu',
  AssetCategory: 'Danh mục tài sản',
  QuotaStandard: 'Tiêu chuẩn định mức',
  AssetModel: 'Dòng thiết bị',
  Asset: 'Tài sản công',
  AssetDocument: 'Hồ sơ đính kèm',
  ProcurementPlan: 'Kế hoạch mua sắm năm',
  TransferRequest: 'Phiếu điều chuyển',
  DisposalRequest: 'Hồ sơ thanh lý / tiêu hủy',
  ConsumableBatch: 'Lô vật tiêu hao',
  SoftwareLicense: 'Bản quyền phần mềm',
  MaintenanceTicket: 'Phiếu sửa chữa 01/BTBDSC',
  IncidentReport: 'Báo cáo sự cố QR',
  AuditSession: 'Đợt kiểm kê QR',
  AuditItem: 'Mục chênh lệch kiểm kê',
  GatePassLog: 'Sổ ra/vào cổng',
  AssetUsageLog: 'Nhật ký sử dụng thiết bị',
  ExploitationContract: 'Hợp đồng cho thuê / Liên kết',
  RegulationDocument: 'Văn bản quy định',
  FeedbackSuggestion: 'Kiến nghị giám sát',
};

export const AUDIT_ACTION_VI: Record<string, string> = {
  SYSTEM_INITIAL_SEED: 'Khởi tạo dữ liệu hệ thống',
  CHANGE_PASSWORD: 'Đổi mật khẩu tài khoản',
  ADMIN_CREATE_USER: 'Tạo tài khoản mới',
  ADMIN_UPDATE_USER: 'Cập nhật tài khoản',
  ADMIN_DELETE_USER: 'Xóa tài khoản',
  ADMIN_RESET_PASSWORD: 'Đặt lại mật khẩu',
  ADMIN_LOCK_USER: 'Khóa tài khoản',
  ADMIN_UNLOCK_USER: 'Mở khóa tài khoản',
  ADMIN_BULK_IMPORT_USER: 'Nhập hàng loạt tài khoản Excel',
  CREATE_DELEGATION: 'Tạo ủy quyền BGH',
  UPDATE_DELEGATION: 'Cập nhật ủy quyền BGH',
  REVOKE_DELEGATION: 'Thu hồi ủy quyền BGH',
  CREATE_ORG_UNIT: 'Tạo đơn vị mới',
  UPDATE_ORG_UNIT: 'Cập nhật đơn vị',
  DELETE_ORG_UNIT: 'Xóa đơn vị',
  CREATE_LOCATION: 'Tạo địa điểm / phòng',
  UPDATE_LOCATION: 'Cập nhật địa điểm / phòng',
  DELETE_LOCATION: 'Xóa địa điểm / phòng',
  CREATE_CATEGORY: 'Tạo danh mục tài sản',
  UPDATE_CATEGORY: 'Cập nhật danh mục tài sản',
  DELETE_CATEGORY: 'Xóa danh mục tài sản',
  CREATE_QUOTA: 'Tạo tiêu chuẩn định mức',
  UPDATE_QUOTA: 'Cập nhật định mức',
  DELETE_QUOTA: 'Xóa định mức',
  CREATE_MODEL: 'Tạo dòng thiết bị',
  UPDATE_MODEL: 'Cập nhật dòng thiết bị',
  DELETE_MODEL: 'Xóa dòng thiết bị',
  CREATE_ASSET_IN_STOCK: 'Nhập kho tài sản mới',
  UPDATE_ASSET: 'Cập nhật hồ sơ tài sản',
  DELETE_ASSET: 'Xóa hồ sơ tài sản',
  REVALUE_ASSET: 'Đánh giá lại nguyên giá',
  ADD_ASSET_DOCUMENT: 'Đính kèm hồ sơ bản cứng',
  DELETE_ASSET_DOCUMENT: 'Xóa hồ sơ đính kèm',
  BULK_IMPORT_LEGACY_ASSET: 'Đồng bộ tài sản từ Excel cũ',
  ALLOCATE_FROM_STOCK: 'Cấp phát bàn giao từ kho',
  RECLAIM_ASSET: 'Thu hồi tài sản về Trường',
  CREATE_CONSUMABLE_BATCH: 'Nhập lô vật tiêu hao',
  UPDATE_CONSUMABLE_BATCH: 'Cập nhật lô vật tiêu hao',
  DELETE_CONSUMABLE_BATCH: 'Xóa lô vật tiêu hao',
  USE_CONSUMABLE: 'Xuất dùng vật tiêu hao',
  DISPOSE_EXPIRED_CONSUMABLE: 'Hủy bỏ vật tiêu hao hết hạn',
  CREATE_SOFTWARE_LICENSE: 'Thêm bản quyền phần mềm',
  UPDATE_SOFTWARE_LICENSE: 'Cập nhật bản quyền phần mềm',
  DELETE_SOFTWARE_LICENSE: 'Xóa bản quyền phần mềm',
  ASSIGN_LICENSE_SEAT: 'Cấp ghế bản quyền phần mềm',
  UNASSIGN_LICENSE_SEAT: 'Thu hồi ghế bản quyền',
  INTRA_UNIT_TRANSFER_COMPLETED: 'Hoàn tất điều chuyển nội bộ',
  INTER_UNIT_TRANSFER_REQUESTED: 'Đề xuất điều chuyển liên đơn vị',
  UPDATE_TRANSFER: 'Cập nhật phiếu điều chuyển',
  DELETE_TRANSFER: 'Hủy/Xóa phiếu điều chuyển',
  APPROVE_INTER_UNIT_TRANSFER: 'Duyệt điều chuyển liên đơn vị',
  INTER_UNIT_TRANSFER_COMPLETED: 'Xác nhận bàn giao liên đơn vị',
  CREATE_DISPOSAL_REQUEST: 'Lập hồ sơ thanh lý / tiêu hủy',
  UPDATE_DISPOSAL: 'Cập nhật hồ sơ thanh lý',
  DELETE_DISPOSAL: 'Hủy/Xóa hồ sơ thanh lý',
  APPROVE_DISPOSAL: 'Phê duyệt thanh lý / tiêu hủy',
  COMPLETE_DISPOSAL: 'Hoàn tất thanh lý / tiêu hủy',
  ORG_RESTRUCTURE_BULK_HANDOVER: 'Chuyển giao hàng loạt tái cơ cấu ĐV',
  CREATE_PROCUREMENT_PLAN: 'Lập kế hoạch mua sắm năm',
  UPDATE_PROCUREMENT_PLAN: 'Cập nhật kế hoạch mua sắm',
  DELETE_PROCUREMENT_PLAN: 'Xóa kế hoạch mua sắm',
  CREATE_MAINTENANCE_01_BTBDSC: 'Lập phiếu sửa chữa 01/BTBDSC',
  UPDATE_MAINTENANCE: 'Cập nhật phiếu bảo trì',
  DELETE_MAINTENANCE: 'Xóa phiếu bảo trì',
  ACCEPT_MAINTENANCE: 'Tiếp nhận sửa chữa',
  COMPLETE_MAINTENANCE: 'Nghiệm thu hoàn tất sửa chữa',
  REPORT_INCIDENT_QR: 'Báo sự cố tài sản qua QR',
  UPDATE_INCIDENT: 'Cập nhật báo cáo sự cố',
  DELETE_INCIDENT: 'Xóa báo cáo sự cố',
  RESOLVE_INCIDENT: 'Xử lý / Bồi thường sự cố',
  CREATE_AUDIT_SESSION: 'Tạo đợt kiểm kê QR',
  UPDATE_AUDIT_SESSION: 'Cập nhật đợt kiểm kê',
  DELETE_AUDIT_SESSION: 'Xóa đợt kiểm kê',
  FINALIZE_AUDIT_SCAN: 'Chốt sổ quét kiểm kê',
  APPROVE_AUDIT_ADJUSTMENT_BR13: 'Duyệt ghi tăng/giảm kiểm kê',
  UPDATE_USAGE_LOG: 'Cập nhật nhật ký sử dụng',
  DELETE_USAGE_LOG: 'Xóa nhật ký sử dụng',
  GATE_CHECK_OUT: 'Ghi nhận tài sản ra cổng',
  GATE_CHECK_IN: 'Xác nhận tài sản trả vào cổng',
  UPDATE_GATE_PASS: 'Cập nhật phiếu ra cổng',
  DELETE_GATE_PASS: 'Xóa phiếu ra cổng',
  CREATE_EXPLOITATION_CONTRACT: 'Lưu hợp đồng cho thuê / liên kết',
  UPDATE_EXPLOITATION_CONTRACT: 'Cập nhật hợp đồng cho thuê',
  DELETE_EXPLOITATION_CONTRACT: 'Xóa hợp đồng cho thuê',
  EXTEND_CONTRACT: 'Gia hạn hợp đồng cho thuê',
  CREATE_REGULATION: 'Thêm văn bản quy định',
  UPDATE_REGULATION: 'Cập nhật văn bản quy định',
  DELETE_REGULATION: 'Xóa văn bản quy định',
  SUBMIT_SUPERVISION_FEEDBACK: 'Gửi kiến nghị giám sát',
  UPDATE_FEEDBACK: 'Cập nhật kiến nghị giám sát',
  DELETE_FEEDBACK: 'Xóa kiến nghị giám sát',
  RESPOND_FEEDBACK: 'Phản hồi kiến nghị giám sát',
  RUN_PERIODIC_DEPRECIATION: 'Chạy khấu hao / hao mòn định kỳ',
};

const ALL_ENUM_VALUES_VI: Record<string, string> = {
  ...WORKFLOW_STATUS_VI,
  ...ASSET_STATUS_VI,
  ...FUNDING_SOURCE_VI,
  ...USAGE_PURPOSE_VI,
  ...DISPOSAL_METHOD_VI,
  ...LEASE_METHOD_VI,
  ...AUDIT_RESULT_VI,
  ...LOCATION_TYPE_VI,
  ...QUOTA_CATEGORY_VI,
  ...BUDGET_SOURCE_VI,
};

export function viEnum(code: string | null | undefined, map?: Record<string, string>): string {
  if (!code) return '—';
  if (map && map[code]) return map[code];
  return ALL_ENUM_VALUES_VI[code] ?? code;
}
