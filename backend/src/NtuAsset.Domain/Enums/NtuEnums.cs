namespace NtuAsset.Domain.Enums;

/// <summary>
/// 9 vai trò chuẩn NTU: 8 vai trò QĐ 686/QĐ-ĐHNT (Điều 11-15) + 1 vai trò Cán bộ/KTV quản lý &amp; vận hành thiết bị (HDSD qlts.ntu.edu.vn).
/// </summary>
public enum SystemRole
{
    RECTOR = 1,           // Hiệu trưởng / Phó Hiệu trưởng (Ban Giám hiệu)
    INFRA_IT_ADMIN = 2,   // Phòng Hạ tầng và Công nghệ thông tin (Chủ trì)
    FINANCE_STAFF = 3,    // Phòng Tài chính (Kế toán tài sản, khấu hao)
    LAB_COORD = 4,        // Trung tâm NC&PT Công nghệ cao
    UNIT_MANAGER = 5,     // Trưởng đơn vị (Khoa, Phòng, Viện, Trung tâm, Trường chuyên ngành)
    STAFF = 6,            // Viên chức, Người lao động (VC, NLĐ)
    GATE_SECURITY = 7,    // Văn phòng Trường (Kiểm soát tài sản ra/vào cổng & PCCC)
    AUDITOR = 8,          // Tổ kiểm tra nội bộ / Ban Thanh tra nhân dân (Read-only, có thời hạn)
    ASSET_TECHNICIAN = 9  // Cán bộ / Kỹ thuật viên trực tiếp quản lý, vận hành tài sản thiết bị
}

public enum UnitLevel
{
    UNIVERSITY = 0,          // Cấp 0: Trường ĐH Nha Trang
    AFFILIATED_UNIT = 1,     // Cấp 1: Trường chuyên ngành / Khoa / Phòng / Viện / Trung tâm
    SUB_UNIT = 2             // Cấp 2: Bộ môn / Phòng Lab / Tổ chuyên môn
}

public enum LocationType
{
    CAMPUS = 1,
    BUILDING = 2,
    FLOOR = 3,
    ROOM = 4,
    LAB = 5,
    WAREHOUSE = 6
}

/// <summary>
/// Vòng đời tài sản (Enum đơn thay thế 3 cờ boolean rời rạc của Snipe-IT).
/// </summary>
public enum AssetStatus
{
    IN_STOCK = 1,
    IN_USE = 2,
    UNDER_MAINTENANCE = 3,
    LEASED_OR_JV = 4,
    RECLAIMED = 5,
    PENDING_DISPOSAL = 6,
    LIQUIDATED = 7,
    DESTROYED = 8,
    LOST_OR_DAMAGED = 9,
    WRITTEN_OFF = 10
}

public enum AssetClass
{
    TANGIBLE = 1,          // Tài sản hữu hình (Điều 7.1.a)
    INTANGIBLE = 2,        // Tài sản vô hình / Phần mềm / CSDL (Điều 7.1.b)
    CONSUMABLE = 3,        // Vật tiêu hao (Điều 18)
    NATURAL_RESOURCE = 4   // Tài sản là tài nguyên (Điều 4.3)
}

public enum FundingSource
{
    STATE_ASSIGNED = 1,
    INVESTMENT_PURCHASE = 2,
    SPONSORSHIP_DONATION_JV = 3,
    SCIENCE_TECH_PROJECT = 4
}

public enum BudgetSource
{
    STATE_BUDGET = 1,
    TUITION_AND_FEES = 2,
    CAREER_REVENUE = 3,
    CAREER_DEV_FUND = 4,
    REWARD_FUND = 5,
    WELFARE_FUND = 6,
    OTHER_LEGAL_FUND = 7
}

public enum UsagePurpose
{
    DIRECT_MISSION = 1,
    AUXILIARY_SUPPORT = 2,
    COMMERCIAL_LEASE_JV = 3
}

public enum QuotaCategory
{
    GENERAL_EQUIPMENT = 1,
    EDU_SPECIALIZED_EQUIPMENT = 2,
    VEHICLE = 3,
    NTU_CUSTOM = 4
}

public enum WorkflowStatus
{
    DRAFT = 1,
    PENDING_REVIEW = 2,
    PENDING_APPROVAL = 3,
    PENDING_MOET_APPROVAL = 4,
    APPROVED = 5,
    REJECTED = 6,
    COMPLETED = 7,
    CANCELLED = 8
}

public enum TransferScope
{
    INTRA_UNIT = 1,  // WF-04A: Điều chuyển nội bộ 1 đơn vị (Trưởng ĐV tự duyệt + gửi thông báo HT&CNTT, Tài chính)
    INTER_UNIT = 2   // WF-04B: Điều chuyển liên đơn vị (Hiệu trưởng/PHT duyệt + HT&CNTT xác nhận bàn giao)
}

public enum DisposalMethod
{
    DEMOLISH_DESTROY = 1,     // Phá dỡ, hủy bỏ (Điều 28.2.a - có thể thu hồi vật tư còn dùng được)
    SALE_AUCTION = 2,         // Bán đấu giá (Điều 27.2, 28.2.b)
    SALE_DIRECT = 3,          // Bán niêm yết giá / chỉ định giá trị nhỏ (Điều 27.2)
    DESTROY_CONFIDENTIAL = 4  // Tiêu hủy bí mật NN / môi trường (Điều 29)
}

public enum DestroyTechnique
{
    NONE = 0,
    CHEMICAL = 1,
    MECHANICAL = 2,
    INCINERATION_BURIAL = 3,
    OTHER = 4
}

public enum RevaluationReason
{
    AUDIT_REVALUATION = 1,            // Điều 33.1.a
    UPGRADE_EXPANSION = 2,            // Điều 33.1.b (kể cả phần bên thuê đầu tư thêm)
    UNACCOUNTED_INITIAL_ASSET = 3,    // Điều 33.1.c: Tài sản chưa hạch toán trên sổ kế toán
    SALE_OR_LIQUIDATION = 4,          // Điều 33.1.d
    SEVERE_DAMAGE = 5,                // Điều 33.1.đ
    LEASE_OR_JV_COLLATERAL = 6,       // Điều 33.1.e
    OTHER = 7                         // Điều 33.1.g
}

public enum ConsumableTxType
{
    STOCK_IN = 1,
    STOCK_OUT_USE = 2,
    EXPIRED_DISPOSAL = 3  // BR-09 (Điều 18.3): Hủy bỏ vật tiêu hao hết hạn / hết giá trị sử dụng
}

public enum MaintenanceType
{
    REPAIR_01_BTBDSC = 1,     // Sửa chữa đột xuất theo Biểu mẫu 01/BTBDSC (Điều 17.7)
    PREVENTIVE_OEM = 2,       // Bảo dưỡng định kỳ khuyến cáo NSX (Điều 15.2.d)
    FIRE_SAFETY_CHECK = 3,    // Kiểm định thiết bị PCCC / An ninh (Điều 14.1)
    UPGRADE = 4               // Nâng cấp, chống xuống cấp (Điều 12.1)
}

public enum IncidentSeverity
{
    DAMAGED = 1,
    LOST = 2,
    ABNORMAL_SIGN = 3,
    DESTROYED_DISASTER = 4
}

public enum CompensationType
{
    NONE_FORCE_MAJEURE = 0,   // Thiên tai, hỏa hoạn, bất khả kháng -> Phòng Tài chính ghi giảm
    IN_KIND_REPLACEMENT = 1,  // BR-20 (Điều 30.2): Bồi thường bằng hiện vật thay thế
    CASH_COMPENSATION = 2     // Bồi thường bằng tiền mua sắm thay thế
}

public enum AuditSessionType
{
    ANNUAL_JAN01 = 1,         // Kiểm kê định kỳ 0h00 ngày 01/01 hằng năm (Điều 34.1)
    ADHOC = 2,                // Kiểm kê đột xuất
    ORG_RESTRUCTURING = 3     // Kiểm kê bàn giao chia tách / sáp nhập / giải thể đơn vị
}

public enum AuditSessionStatus
{
    IN_PROGRESS = 1,
    RECONCILING = 2,
    CLOSED = 3
}

public enum AuditResult
{
    PENDING = 0,
    MATCHED = 1,
    WRONG_LOCATION = 2,
    BROKEN = 3,
    UNUSED = 4,
    MISSING = 5,
    SURPLUS = 6
}

public enum AdjustmentStatus
{
    NONE = 0,
    PENDING_APPROVAL = 1,     // BR-13 (Điều 34.3): Chờ Phòng Tài chính + BGH phê duyệt ghi tăng/giảm
    APPROVED_APPLIED = 2,
    REJECTED = 3
}

public enum LeaseMethod
{
    DIRECT_LEASE = 1,         // BR-10 (Điều 24.3.b): < 30 ngày HOẶC < 50 triệu VNĐ
    AUCTION = 2               // Đấu giá cho thuê tài sản công
}
