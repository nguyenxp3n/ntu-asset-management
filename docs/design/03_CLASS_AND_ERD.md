# 03. SƠ ĐỒ LỚP MIỀN (DOMAIN CLASS DIAGRAM) & THIẾT KẾ CƠ SỞ DỮ LIỆU (ERD)

> **Căn cứ nghiệp vụ:** [`QUY_CHUAN_NGHIEP_VU_QD686.md`](../../QUY_CHUAN_NGHIEP_VU_QD686.md) (QĐ số 686/QĐ-ĐHNT ngày 11/5/2026)  
> **Nền tảng kỹ thuật:** C# 14 / ASP.NET Core `.NET 10 LTS` (`net10.0`) + Entity Framework Core 10 + **PostgreSQL** (`JSONB` + GIN Index, 100% Foreign Keys & Constraints — khắc phục triệt để 8 lỗi thiết kế của Snipe-IT).

---

## 1. Domain Class Diagram (Hướng đối tượng chuẩn C# 14 / .NET 10)

### 1.1. Nhóm Thực thể Tổ chức, Người dùng, Phân quyền & Ủy quyền

```mermaid
classDiagram
    class BaseEntity {
        <<abstract>>
        +Guid Id
        +DateTimeOffset CreatedAt
        +DateTimeOffset? UpdatedAt
    }

    class OrganizationUnit {
        +string Code
        +string Name
        +Guid? ParentUnitId
        +UnitLevel Level
        +bool IsIndependentAccounting
        +bool IsActive
        +CanPublishOwnDisclosure() bool
    }

    class Location {
        +string Code
        +string Name
        +Guid UnitId
        +Guid? ParentLocationId
        +LocationType Type
        +bool IsSharedFacility
    }

    class User {
        +string EmployeeCode
        +string FullName
        +string Email
        +string PasswordHash
        +Guid UnitId
        +bool IsActive
        +bool MustChangePassword
        +DateTimeOffset? LastLoginAt
        +RequirePasswordChange() void
        +Deactivate() void
    }

    class UserRole {
        +Guid UserId
        +SystemRole Role
        +DateTimeOffset? ValidFrom
        +DateTimeOffset? ValidTo
        +IsCurrentlyValid(DateTimeOffset now) bool
    }

    class ApproverDelegation {
        +Guid DelegatorId
        +Guid DelegateId
        +string Scope
        +DateTimeOffset ValidFrom
        +DateTimeOffset ValidTo
        +bool IsRevoked
        +IsActiveAt(DateTimeOffset now) bool
    }

    BaseEntity <|-- OrganizationUnit
    BaseEntity <|-- Location
    BaseEntity <|-- User
    BaseEntity <|-- UserRole
    BaseEntity <|-- ApproverDelegation

    OrganizationUnit "0..1" --> "*" OrganizationUnit : parent
    OrganizationUnit "1" --> "*" Location : manages
    Location "0..1" --> "*" Location : building_to_room
    OrganizationUnit "1" --> "*" User : belongs_to
    User "1" --> "*" UserRole : assigned_roles
    User "1" --> "*" ApproverDelegation : delegates
```

### 1.2. Nhóm Thực thể Lõi Tài sản, Định mức, Vật tiêu hao, Bản quyền & Đánh giá lại

```mermaid
classDiagram
    class AssetStatus {
        <<enumeration>>
        IN_STOCK
        IN_USE
        UNDER_MAINTENANCE
        LEASED_OR_JV
        RECLAIMED
        PENDING_DISPOSAL
        LIQUIDATED
        DESTROYED
        LOST_OR_DAMAGED
        WRITTEN_OFF
    }

    class AssetClass {
        <<enumeration>>
        TANGIBLE
        INTANGIBLE
        CONSUMABLE
        NATURAL_RESOURCE
    }

    class FundingSource {
        <<enumeration>>
        STATE_ASSIGNED
        INVESTMENT_PURCHASE
        SPONSORSHIP_DONATION_JV
        SCIENCE_TECH_PROJECT
    }

    class UsagePurpose {
        <<enumeration>>
        DIRECT_MISSION
        AUXILIARY_SUPPORT
        COMMERCIAL_LEASE_JV
    }

    class AssetCategory {
        +string Code
        +string Name
        +AssetClass AssetClass
        +decimal DefaultDepreciationRate
        +int DefaultUsefulLifeMonths
        +JsonDocument SpecSchemaJson
    }

    class QuotaStandard {
        +string Code
        +string Name
        +QuotaCategory Category
        +Guid AssetCategoryId
        +int MaxQuantityPerUnit
        +decimal MaxUnitPrice
        +ApprovalStatus Status
    }

    class AssetModel {
        +string Code
        +string Name
        +Guid CategoryId
        +string Manufacturer
        +int? MaintenanceIntervalDays
        +JsonDocument DefaultSpecsJson
    }

    class Asset {
        +string AssetCode
        +string QrCode
        +string Name
        +Guid ModelId
        +AssetClass AssetClass
        +AssetStatus Status
        +FundingSource FundingSource
        +UsagePurpose UsagePurpose
        +Guid ManagingUnitId
        +Guid? HomeLocationId
        +Guid? CurrentLocationId
        +Guid? AssignedUserId
        +decimal OriginalCost
        +decimal AccumulatedDepreciation
        +decimal RemainingValue
        +DateOnly? PutInUseDate
        +DateOnly? NextMaintenanceDueDate
        +bool IsStateSecret
        +bool IsUnderLeaseOrJv
        +bool IsPhysicalInventoryOnly
        +bool IsPendingAccountingValuation
        +Guid? ReplacesAssetId
        +JsonDocument CustomSpecsJson
        +EnsureTransferable() void
        +RequiresMoetApprovalForDisposal() bool
        +ApplyRevaluation(decimal newValue) void
    }

    class AssetRevaluation {
        +Guid AssetId
        +RevaluationReason Reason
        +decimal OldOriginalCost
        +decimal NewOriginalCost
        +string DecisionNo
        +Guid ApprovedById
    }

    class AssetDocument {
        +Guid AssetId
        +string DocType
        +string FileUrl
        +Guid PhysicalArchiveUnitId
        +string ArchiveLocationNote
    }

    class ConsumableBatch {
        +string Code
        +string Name
        +Guid CategoryId
        +Guid UnitId
        +bool IsConsumedOnUse
        +int QuantityOnHand
        +DateOnly? ExpiryDate
        +DeductStock(int qty) void
        +CanDisposeExpired(DateOnly today) bool
    }

    class SoftwareLicense {
        +string Code
        +string Name
        +string LicenseKeyEncrypted
        +int TotalSeats
        +int AssignedSeats
        +DateOnly? ExpiryDate
        +decimal OriginalCost
    }

    AssetCategory "1" --> "*" AssetModel : classifies
    AssetCategory "1" --> "*" QuotaStandard : governs
    AssetModel "1" --> "*" Asset : instantiates
    Asset "1" --> "*" AssetRevaluation : revaluations
    Asset "1" --> "*" AssetDocument : documents
    Asset "0..1" --> "0..1" Asset : replaces_lost_asset
    AssetCategory "1" --> "*" ConsumableBatch : stocks
```

### 1.3. Nhóm Thực thể Nghiệp vụ Vòng đời, Kiểm kê QR, Khai thác & Audit Trail

```mermaid
classDiagram
    class ProcurementPlan {
        +int FiscalYear
        +Guid UnitId
        +BudgetSource BudgetSource
        +decimal TotalEstimatedCost
        +WorkflowStatus Status
        +bool ExceedsQuotaWarning
    }

    class TransferRequest {
        +string RequestNo
        +Guid AssetId
        +TransferScope Scope
        +Guid FromUnitId
        +Guid ToUnitId
        +Guid? FromLocationId
        +Guid? ToLocationId
        +decimal PaymentAmount
        +WorkflowStatus Status
        +Guid? ApprovedById
        +Guid? ActedAsDelegateForId
        +Guid? ConfirmedByHtId
    }

    class MaintenanceTicket {
        +string FormCode
        +Guid AssetId
        +Guid ReportedById
        +MaintenanceType Type
        +string IssueDescription
        +decimal ActualCost
        +bool IsRecoveryInitiative
        +WorkflowStatus Status
    }

    class DisposalRequest {
        +string RequestNo
        +Guid AssetId
        +DisposalMethod Method
        +string Reason
        +bool RequiresMoetApproval
        +decimal ProceedsAmount
        +decimal ExpenseAmount
        +decimal NetSupplementAmount
        +WorkflowStatus Status
    }

    class IncidentReport {
        +string ReportNo
        +Guid AssetId
        +Guid ReporterId
        +bool IsCrossUnitReport
        +IncidentSeverity Type
        +bool IsForceMajeure
        +CompensationType? CompensationType
        +decimal? CompensationAmount
        +WorkflowStatus Status
    }

    class AuditSession {
        +string SessionCode
        +string Title
        +AuditSessionType Type
        +DateTimeOffset CutoffTimestamp
        +Guid? ScopeUnitId
        +AuditSessionStatus Status
    }

    class AuditItem {
        +Guid SessionId
        +Guid? AssetId
        +Guid? ExpectedLocationId
        +Guid? ActualLocationId
        +AuditResult Result
        +Guid? ScannedById
        +DateTimeOffset? ScannedAt
        +AdjustmentStatus AdjustmentStatus
    }

    class ExploitationContract {
        +string ProposalNo
        +string ContractNo
        +Guid AssetId
        +LeaseMethod Method
        +DateOnly StartDate
        +DateOnly EndDate
        +decimal ContractValue
        +decimal LesseeAddedInvestmentValue
        +decimal TotalOperatingCosts
        +bool HasThreeRequiredDocs
        +ValidateExtension(DateOnly newEnd, decimal newPrice) bool
    }

    class AuditLog {
        +Guid Id
        +string EntityName
        +Guid EntityId
        +string Action
        +Guid ActorId
        +Guid? ActedAsDelegateForId
        +string DocumentRefNo
        +JsonDocument BeforeJson
        +JsonDocument AfterJson
        +DateTimeOffset OccurredAt
    }

    AuditSession "1" --> "*" AuditItem : tracks
```

---

## 2. Sơ đồ Thực thể Liên kết Quan hệ (Relational ERD — 28 Bảng PostgreSQL)

> **Nguyên tắc thiết kế Database:** 100% Khóa ngoại (`FK`), ràng buộc miền (`CHECK`), chỉ mục duy nhất (`UNIQUE`), `JSONB` + GIN Index cho thông số kỹ thuật động, khóa `payment_amount = 0` cho điều chuyển, Audit Log dạng append-only (không sửa/xóa).

### 2.1. ERD Nhóm 1 — Tổ chức, Người dùng, Tài sản lõi & Tài chính (13 Bảng)

```mermaid
erDiagram
    organization_units ||--o{ organization_units : "parent_unit_id"
    organization_units ||--o{ locations : "unit_id"
    locations ||--o{ locations : "parent_location_id"
    organization_units ||--o{ users : "unit_id"
    users ||--o{ user_roles : "user_id"
    users ||--o{ refresh_tokens : "user_id"
    users ||--o{ approver_delegations : "delegator_id"
    users ||--o{ approver_delegations : "delegate_id"

    asset_categories ||--o{ asset_models : "category_id"
    asset_categories ||--o{ quota_standards : "asset_category_id"
    asset_models ||--o{ assets : "model_id"
    organization_units ||--o{ assets : "managing_unit_id"
    locations ||--o{ assets : "home_location_id"
    locations ||--o{ assets : "current_location_id"
    users ||--o{ assets : "assigned_user_id"
    assets ||--o{ assets : "replaces_asset_id"
    assets ||--o{ asset_revaluations : "asset_id"
    assets ||--o{ asset_documents : "asset_id"
    organization_units ||--o{ asset_documents : "physical_archive_unit_id"

    organization_units {
        uuid id PK
        varchar code UK
        varchar name
        uuid parent_unit_id FK
        varchar level
        boolean is_independent_accounting
        boolean is_active
    }

    locations {
        uuid id PK
        varchar code UK
        varchar name
        uuid unit_id FK
        uuid parent_location_id FK
        varchar location_type
        boolean is_shared_facility
    }

    users {
        uuid id PK
        varchar employee_code UK
        varchar full_name
        varchar email UK
        varchar password_hash
        uuid unit_id FK
        boolean is_active
        boolean must_change_password
        timestamptz last_login_at
    }

    user_roles {
        uuid id PK
        uuid user_id FK
        varchar role_code
        timestamptz valid_from
        timestamptz valid_to
    }

    refresh_tokens {
        uuid id PK
        uuid user_id FK
        varchar token_hash UK
        timestamptz expires_at
        boolean is_revoked
    }

    approver_delegations {
        uuid id PK
        uuid delegator_id FK
        uuid delegate_id FK
        varchar scope
        timestamptz valid_from
        timestamptz valid_to
        boolean is_revoked
    }

    asset_categories {
        uuid id PK
        varchar code UK
        varchar name
        varchar asset_class
        decimal default_depreciation_rate
        int default_useful_life_months
        jsonb spec_schema_json
    }

    quota_standards {
        uuid id PK
        varchar code UK
        varchar quota_category
        uuid asset_category_id FK
        int max_qty_per_unit
        decimal max_unit_price
        varchar approval_status
    }

    asset_models {
        uuid id PK
        varchar code UK
        varchar name
        uuid category_id FK
        varchar manufacturer
        int maintenance_interval_days
        jsonb default_specs_json
    }

    assets {
        uuid id PK
        varchar asset_code UK
        varchar qr_code UK
        varchar name
        uuid model_id FK
        varchar asset_class
        varchar status
        varchar funding_source
        varchar usage_purpose
        uuid managing_unit_id FK
        uuid home_location_id FK
        uuid current_location_id FK
        uuid assigned_user_id FK
        uuid quota_standard_id FK
        uuid replaces_asset_id FK
        decimal original_cost
        decimal depreciation_rate
        decimal accumulated_depreciation
        decimal remaining_value
        date put_in_use_date
        date next_maintenance_due_date
        varchar insurance_policy_no
        date insurance_expiry
        boolean is_state_secret
        boolean is_under_lease_or_jv
        boolean is_physical_inventory_only
        boolean is_pending_accounting_valuation
        jsonb custom_specs_json
    }

    asset_revaluations {
        uuid id PK
        uuid asset_id FK
        varchar reason
        decimal old_original_cost
        decimal new_original_cost
        varchar decision_no
        uuid approved_by_id FK
        timestamptz revalued_at
    }

    asset_documents {
        uuid id PK
        uuid asset_id FK
        varchar doc_type
        varchar file_name
        varchar file_url
        uuid physical_archive_unit_id FK
        varchar archive_location_note
    }

    depreciation_runs {
        uuid id PK
        int fiscal_year
        int fiscal_quarter
        uuid executed_by_id FK
        decimal total_depreciation_amount
        timestamptz executed_at
    }
```

### 2.2. ERD Nhóm 2 — Vòng đời, Vật tiêu hao, Bản quyền, Kiểm kê QR, Khai thác & Công khai (15 Bảng)

```mermaid
erDiagram
    assets ||--o{ transfer_requests : "asset_id"
    assets ||--o{ maintenance_tickets : "asset_id"
    assets ||--o{ disposal_requests : "asset_id"
    assets ||--o{ incident_reports : "asset_id"
    assets ||--o{ asset_usage_logs : "asset_id"
    assets ||--o{ gate_pass_logs : "asset_id"
    assets ||--o{ exploitation_contracts : "asset_id"
    assets ||--o{ audit_items : "asset_id"

    audit_sessions ||--o{ audit_items : "session_id"
    consumable_batches ||--o{ consumable_transactions : "batch_id"
    software_licenses ||--o{ license_assignments : "license_id"

    procurement_plans {
        uuid id PK
        int fiscal_year
        uuid unit_id FK
        varchar budget_source
        decimal total_estimated_cost
        boolean exceeds_quota_warning
        varchar status
        jsonb line_items_json
    }

    transfer_requests {
        uuid id PK
        varchar request_no UK
        uuid asset_id FK
        varchar scope
        uuid from_unit_id FK
        uuid to_unit_id FK
        uuid from_location_id FK
        uuid to_location_id FK
        decimal payment_amount
        varchar status
        uuid approved_by_id FK
        uuid acted_as_delegate_for_id FK
        uuid confirmed_by_ht_id FK
        timestamptz completed_at
    }

    maintenance_tickets {
        uuid id PK
        varchar form_code UK
        uuid asset_id FK
        uuid reported_by_id FK
        varchar maintenance_type
        text issue_description
        decimal actual_cost
        boolean is_recovery_initiative
        varchar status
        timestamptz completed_at
    }

    disposal_requests {
        uuid id PK
        varchar request_no UK
        uuid asset_id FK
        varchar disposal_method
        varchar destroy_technique
        text reason
        boolean requires_moet_approval
        decimal proceeds_amount
        decimal expense_amount
        decimal net_supplement_amount
        varchar status
        uuid approved_by_id FK
    }

    incident_reports {
        uuid id PK
        varchar report_no UK
        uuid asset_id FK
        uuid reporter_id FK
        boolean is_cross_unit_report
        varchar incident_type
        text description
        boolean is_force_majeure
        varchar compensation_type
        decimal compensation_amount
        varchar status
    }

    audit_sessions {
        uuid id PK
        varchar session_code UK
        varchar title
        varchar session_type
        timestamptz cutoff_timestamp
        uuid scope_unit_id FK
        varchar status
    }

    audit_items {
        uuid id PK
        uuid session_id FK
        uuid asset_id FK
        uuid expected_location_id FK
        uuid actual_location_id FK
        varchar result
        uuid scanned_by_id FK
        timestamptz scanned_at
        varchar adjustment_status
        text note
    }

    consumable_batches {
        uuid id PK
        varchar batch_code UK
        varchar name
        uuid category_id FK
        uuid unit_id FK
        boolean is_consumed_on_use
        int quantity_on_hand
        date expiry_date
        decimal unit_price
    }

    consumable_transactions {
        uuid id PK
        uuid batch_id FK
        varchar tx_type
        int quantity_delta
        uuid actor_id FK
        uuid confirmed_by_finance_id FK
        text reason
        timestamptz created_at
    }

    software_licenses {
        uuid id PK
        varchar code UK
        varchar name
        varchar license_key_enc
        int total_seats
        date expiry_date
        decimal original_cost
        uuid managing_unit_id FK
    }

    license_assignments {
        uuid id PK
        uuid license_id FK
        uuid asset_id FK
        uuid user_id FK
        timestamptz assigned_at
    }

    asset_usage_logs {
        uuid id PK
        uuid asset_id FK
        uuid logged_by_id FK
        date usage_date
        decimal hours_used
        int session_count
        text note
    }

    gate_pass_logs {
        uuid id PK
        uuid asset_id FK
        uuid carrier_user_id FK
        uuid security_user_id FK
        varchar purpose
        timestamptz checked_out_at
        timestamptz returned_at
    }

    exploitation_contracts {
        uuid id PK
        varchar proposal_no
        varchar contract_no UK
        uuid asset_id FK
        uuid parent_proposal_id FK
        varchar lease_method
        date start_date
        date end_date
        decimal contract_value
        decimal lessee_added_investment_value
        decimal cost_depreciation
        decimal cost_valuation_auction
        decimal cost_management
        decimal cost_other
        boolean has_three_required_docs
        varchar status
    }

    audit_logs {
        uuid id PK
        varchar entity_name
        uuid entity_id
        varchar action
        uuid actor_id FK
        uuid acted_as_delegate_for_id FK
        varchar document_ref_no
        jsonb before_json
        jsonb after_json
        timestamptz occurred_at
    }
```

> **Ghi chú bổ sung 3 bảng hệ thống gọn (tổng cộng 28 + 3 = 31 bảng sạch, 0 cột thừa):**
> - `regulation_documents` *(Kho văn bản QĐ 686, định mức, nội quy — Điều 8.3.a, 12.9)*
> - `feedback_suggestions` *(Hộp thư kiến nghị giám sát & phản ánh vướng mắc — Điều 8.3.a, 15.2.c, 37.5)*
> - `notifications` & `system_settings` *(Key-Value JSONB — thay thế bảng `settings` 160+ cột của Snipe-IT)*

---

## 3. Chiến lược Indexing & Ràng buộc PostgreSQL (Constraints)

| Bảng | Index / Constraint bắt buộc | Mục đích & Tối ưu hiệu năng |
| :--- | :--- | :--- |
| `users` | `UNIQUE (employee_code)`, `UNIQUE (email)` | Đăng nhập tức thì bằng MCB/MGV hoặc Email; cấm trùng tài khoản. |
| `assets` | `UNIQUE (asset_code)`, `UNIQUE (qr_code)` | Quét QR trên mobile tìm tài sản trong `< 5ms`. |
| `assets` | `INDEX idx_assets_unit_status (managing_unit_id, status)` | Lọc nhanh danh sách tài sản theo Khoa/Phòng & Trạng thái. |
| `assets` | `INDEX idx_assets_public (is_state_secret, status) WHERE is_state_secret = false` | Partial Index tăng tốc Cổng Công khai `01–04/CKTS` & bảo vệ `BR-11`. |
| `assets` | `GIN INDEX idx_assets_custom_specs ON assets USING GIN (custom_specs_json)` | Tìm kiếm thông số kỹ thuật động (`JSONB`) không cần `ALTER TABLE`. |
| `transfer_requests` | `CHECK (payment_amount = 0)` | Ép cứng Điều 26.4 QĐ 686 ngay ở tầng Database (`BR-05`). |
| `consumable_batches` | `CHECK (quantity_on_hand >= 0)` | Cấm tuyệt đối tồn kho vật tiêu hao âm. |
| `audit_logs` | `INDEX idx_audit_entity (entity_name, entity_id, occurred_at DESC)` | Truy vết tức thì toàn bộ lịch sử 1 tài sản; revoke `UPDATE/DELETE` trên role app DB. |
| `audit_items` | `UNIQUE (session_id, asset_id) WHERE asset_id IS NOT NULL` | Tránh quét trùng 1 tài sản thành 2 dòng trong cùng đợt kiểm kê. |

---

## 4. Ma trận Ánh xạ 22 Quy tắc Cứng (`BR-01` → `BR-22`) & 4 Cảnh báo (`ALERT-01` → `ALERT-04`) vào Schema

| Mã Rule / Alert | Cơ chế thực thi ở Database / Domain / Service Layer |
| :--- | :--- |
| **`BR-01`** | Cột `assets.managing_unit_id NOT NULL` khi `status = 'IN_USE'`; FK bắt buộc tới `organization_units`. |
| **`BR-02`** | Giá trị mặc định `assets.status = 'IN_STOCK'` khi nhập kho mới/tài trợ. |
| **`BR-03`** | `transfer_requests.confirmed_by_ht_id` bắt buộc khác `NULL` trước khi Transaction đổi `assets.managing_unit_id`. |
| **`BR-04`** | `QuotaService` đếm `COUNT(assets)` theo `(managing_unit_id, category_id)` đối chiếu `quota_standards.max_qty_per_unit`. |
| **`BR-05`** | `Asset.EnsureTransferable()` ném `422` nếu `is_under_lease_or_jv == true` + `CHECK (transfer_requests.payment_amount = 0)`. |
| **`BR-06`** | `Asset.RequiresMoetApprovalForDisposal()` kiểm tra `category` là nhà/công trình && `original_cost >= 500_000_000m` → set `requires_moet_approval = true`. |
| **`BR-07`** | Khi `assets.status == 'RECLAIMED'`, API tách phụ kiện/linh kiện chặn cứng HTTP `422`. |
| **`BR-08`** | Trong Transaction hoàn tất `DisposalRequest` (`DESTROY/DEMOLISH`), tùy chọn sinh bản ghi mới vào `assets` (`status = 'IN_STOCK'`, `funding_source = 'STATE_ASSIGNED'`). |
| **`BR-09`** | `consumable_batches.is_consumed_on_use` + `consumable_transactions.tx_type = 'EXPIRED_DISPOSAL'` yêu cầu `confirmed_by_finance_id NOT NULL`. |
| **`BR-10`** | `ExploitationContractService` kiểm tra `(end - start < 30 days || value < 50_000_000)` cho `DIRECT_LEASE`; `ValidateExtension()` ép `newDuration <= oldDuration && newPrice >= oldPrice`. |
| **`BR-11`** | Toàn bộ Query Cổng Công khai đi qua `PublicDisclosureService` với bộ lọc bắt buộc `.Where(a => !a.IsStateSecret)`. |
| **`BR-12`** | Chặn tạo `ExploitationContract` nếu `asset.DepreciationRate <= 0` (trừ nhóm không khấu hao). |
| **`BR-13`** | `audit_items.adjustment_status` (`PENDING` → `APPROVED_BY_RECTOR`) mới kích hoạt Transaction ghi tăng/giảm của `FINANCE_STAFF`. |
| **`BR-14`** | Mọi Service thay đổi trạng thái/sở hữu/giá trị đều gọi `AuditLogService.AppendAsync()` trong cùng `DbContext.Database.BeginTransactionAsync()`. |
| **`BR-15`** | API `PUT /api/assets/{id}` cấm ghi đè `original_cost` khi đã vào sổ; chỉ `RevaluationService` mới cập nhật `original_cost` kèm ghi `asset_revaluations`. |
| **`BR-16`** | `ApprovalAuthService` kiểm tra `Role == RECTOR` hoặc tồn tại `approver_delegations` khớp `scope`, `!is_revoked`, `now BETWEEN valid_from AND valid_to`. |
| **`BR-17`** | Middleware/Policy kiểm tra `user_roles` với `valid_to IS NULL OR valid_to >= NOW()` cho mọi request. |
| **`BR-18`** | `exploitation_contracts.has_three_required_docs == true` mới cho trình duyệt; thêm TS mới bắt buộc tạo bản ghi mới gắn `parent_proposal_id`. |
| **`BR-19`** | Endpoint `POST /api/incidents` không giới hạn `currentUser.UnitId == asset.ManagingUnitId`; tự đánh dấu `is_cross_unit_report = true` & bắn notification. |
| **`BR-20`** | FK `assets.replaces_asset_id` nối tài sản bồi thường hiện vật với tài sản gốc ở trạng thái `WRITTEN_OFF`. |
| **`BR-21`** | Endpoint công khai chấp nhận `unitId` nếu `organization_units.is_independent_accounting == true` và lọc đệ quy theo cây đơn vị. |
| **`BR-22`** | `asset_documents.physical_archive_unit_id NOT NULL` FK tới `organization_units`. |
| **`ALERT-01`** | Query tài sản `IN_USE` không có `asset_usage_logs` trong `> 90 ngày` (hoặc tỷ lệ giờ dùng `< 10%`). |
| **`ALERT-02`** | Query `SUM(maintenance_tickets.actual_cost)` theo `asset_id` so sánh `> 50% original_cost` hoặc `> 70% remaining_value` hoặc `>= 3` lần hỏng/12 tháng. |
| **`ALERT-03`** | Query `assets` có `next_maintenance_due_date <= CURRENT_DATE + INTERVAL '15 days'`. |
| **`ALERT-04`** | Query `exploitation_contracts.end_date`, `assets.insurance_expiry`, `consumable_batches.expiry_date`, `software_licenses.expiry_date <= CURRENT_DATE + INTERVAL '30 days'`. |
