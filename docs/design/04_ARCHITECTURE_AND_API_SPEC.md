# 04. KIẾN TRÚC HỆ THỐNG, TRIỂN KHAI & ĐẶC TẢ REST API

> **Tech Stack đã chốt (Phương án A):** C# 14 / ASP.NET Core **`.NET 10 LTS` (`net10.0`)** + EF Core 10 + **PostgreSQL** + **React (Vite + TypeScript + TailwindCSS + shadcn/ui)** + `QuestPDF` + `ClosedXML` + `html5-qrcode`.  
> **Mô hình Quản trị (Cách 1):** 01 ứng dụng Web nội bộ thống nhất, có trang Admin `/admin/users` tạo tài khoản/mật khẩu/quyền (không mở tự đăng ký công khai) và Cổng Công khai `/cong-khai`.

---

## 1. Sơ đồ Kiến trúc Thành phần (Component Diagram — Clean Modular Monolith 4 Lớp)

```mermaid
flowchart TB
    subgraph CLIENT["TẦNG TRÌNH BÀY (Presentation Layer — React 19 + Vite + TS + shadcn/ui)"]
        UI_AUTH["Cổng Đăng nhập (/login)\n& Đổi mật khẩu lần đầu"]
        UI_ADMIN["Trang Quản trị (/admin/*)\nUsers, Delegations, Org Tree, Quotas"]
        UI_OPS["Nghiệp vụ Tài sản\nKho, Bàn giao, Sửa chữa, Thanh lý"]
        UI_MOBILE["Giao diện Mobile QR\n(html5-qrcode: Kiểm kê, Báo sự cố, Cổng)"]
        UI_PUBLIC["Cổng Công khai (/cong-khai)\n01-04/CKTS, Văn bản, Kiến nghị"]
        UI_DASH["Dashboard & Smart Alerts\n(ALERT-01..04, Báo cáo Quý/Đảng ủy)"]
    end

    subgraph API["TẦNG API (ASP.NET Core .NET 10 LTS — REST + JWT + RBAC)"]
        MW_AUTH["JWT Bearer + Active Role/Expiry Guard\n(BR-16 Delegation, BR-17 Auditor Expiry)"]
        CTRL["REST Controllers\n(1 API duy nhất — Không tách Web/API thừa)"]
        VAL["FluentValidation / Model Validation\n& Global Exception Handler (RFC 7807)"]
    end

    subgraph APP["TẦNG ỨNG DỤNG (Application Services — Workflow & Business Rules)"]
        SVC_IAM["Identity, User Admin & OrgService"]
        SVC_LIFE["AssetLifecycleService\n(WF-01..06, WF-10 + 22 BR)"]
        SVC_OPS["Maintenance, Incident & AuditService\n(WF-03, WF-07, WF-08, WF-09)"]
        SVC_FIN["Depreciation, Revaluation & ContractService"]
        SVC_SMART["SmartAlert & PublicDisclosureService\n(ALERT-01..04, BR-11, 01-04/CKTS)"]
        SVC_DOC["Export/Import Adapter\n(QuestPDF + ClosedXML Bulk Import/Export)"]
        SVC_LOG["Explicit AuditLogService\n(Append-only cùng DB Transaction)"]
    end

    subgraph INFRA["TẦNG HẠ TẦNG & DỮ LIỆU (Domain & Infrastructure)"]
        EFCORE["Entity Framework Core 10\n(Npgsql Provider + JSONB Mapping)"]
        PG[("PostgreSQL 16/17\n(Docker Compose)\n100% FK + GIN Index")]
        FILES[("Local File Storage / Volume\n(Ảnh hiện trường, Hồ sơ PDF, Tem QR)")]
    end

    CLIENT -->|"HTTPS / JSON + Multipart"| MW_AUTH
    MW_AUTH --> CTRL
    CTRL --> VAL
    VAL --> APP
    SVC_LIFE --> SVC_LOG
    SVC_OPS --> SVC_LOG
    SVC_FIN --> SVC_LOG
    SVC_IAM --> SVC_LOG
    APP --> EFCORE
    SVC_DOC --> FILES
    SVC_OPS --> FILES
    EFCORE --> PG
```

---

## 2. Sơ đồ Triển khai (Deployment Diagram)

```mermaid
flowchart LR
    subgraph DEVICES["Thiết bị Người dùng (Mạng nội bộ NTU / Demo Local)"]
        PC["Trình duyệt Desktop\n(Hiệu trưởng, HT&CNTT,\nTài chính, Trưởng ĐV, Thanh tra)"]
        MOB["Trình duyệt Mobile\n(Camera quét QR qua HTTPS:\nKiểm kê, Báo sự cố, Cổng)"]
    end

    subgraph HOST["Máy chủ Ứng dụng / Docker Host"]
        subgraph DOCKER["Docker Compose Stack"]
            FE["Container / Vite Static Server\nReact SPA (Nginx / Port 5173-80)"]
            BE["ASP.NET Core .NET 10 API\nKestrel (Port 5000 / HTTPS)"]
            DB[("PostgreSQL 16/17 Container\n(Port 5432 + Persistent Volume)")]
            VOL[("File Storage Volume\n/uploads (Ảnh, Hồ sơ PDF)")]
        end
    end

    PC -->|"HTTP/HTTPS"| FE
    MOB -->|"HTTPS (Camera API)"| FE
    FE -->|"REST API /api/*"| BE
    BE -->|"TCP 5432 (Npgsql)"| DB
    BE -->|"Read/Write"| VOL
```

*(Lưu ý kỹ thuật cho Mobile QR: Trình duyệt di động yêu cầu **HTTPS** hoặc `localhost` để mở Camera qua `html5-qrcode`. Khi demo trên mạng LAN bằng điện thoại thật, dùng chứng chỉ dev HTTPS cục bộ hoặc tunnel HTTPS để quét mượt).*

---

## 3. Cấu trúc Mã nguồn Monorepo Chuẩn (Phase 2 Scaffolding)

```text
ntu-asset-management/
├── docker-compose.yml                  # PostgreSQL 16/17 + pgAdmin (tùy chọn)
├── backend/
│   ├── NtuAsset.sln
│   └── src/
│       ├── NtuAsset.Domain/            # Entities, Enums, Domain Exceptions (0 dependency)
│       ├── NtuAsset.Application/       # DTOs, Services, Business Rules (BR-01..22), Validators
│       ├── NtuAsset.Infrastructure/    # EF Core 10 DbContext, Migrations, SeedData, QuestPDF, ClosedXML
│       └── NtuAsset.Api/               # Controllers, Auth/RBAC Policies, Middleware, Program.cs
│   └── tests/
│       ├── NtuAsset.UnitTests/         # Unit test 22 Business Rules & State Transitions
│       └── NtuAsset.IntegrationTests/  # Test API + RBAC 403 + DB Transaction Rollback
├── frontend/                           # React + Vite + TypeScript + TailwindCSS + shadcn/ui
│   └── src/
│       ├── features/                   # auth, admin-users, assets, transfers, maintenance, audit-qr, public-disclosure, dashboard
│       ├── components/                 # UI primitives (shadcn/ui), QrScannerModal, RoleGuard
│       └── lib/                        # Axios client (JWT + Refresh interceptor), types
└── docs/
    └── design/                         # 01_USE_CASE_UML.md .. 04_ARCHITECTURE_AND_API_SPEC.md
```

---

## 4. Đặc tả Danh mục REST API Endpoints (Contract chuẩn hóa)

Tất cả endpoint trả JSON theo chuẩn thống nhất, lỗi nghiệp vụ trả chuẩn **RFC 7807 (`ProblemDetails`)** kèm mã quy tắc `errorCode` (ví dụ `"BR_05_ASSET_UNDER_LEASE"`).

### 4.1. Nhóm Auth & Trang Admin Quản trị Tài khoản (`/api/auth/*`, `/api/admin/*`)

| Method | Endpoint | Roles cho phép | Mô tả & Quy tắc áp dụng |
| :--- | :--- | :--- | :--- |
| `POST` | `/api/auth/login` | Public | Đăng nhập bằng `employeeCode` (MCB/MGV) hoặc `email` + password. Trả `requirePasswordChange` nếu `must_change_password = true`. |
| `POST` | `/api/auth/refresh` | Authenticated | Cấp mới JWT Access Token bằng Refresh Token hợp lệ. |
| `POST` | `/api/auth/change-password` | Authenticated | Đổi mật khẩu (bắt buộc ở lần đăng nhập đầu tiên). |
| `GET` | `/api/auth/me` | Authenticated | Lấy hồ sơ, đơn vị, danh sách Role còn hiệu lực (`BR-17`) và quyền ủy quyền hiện tại (`BR-16`). |
| `GET` | `/api/admin/users` | `INFRA_IT_ADMIN` | Danh sách tài khoản (lọc theo đơn vị, vai trò, trạng thái khóa). |
| `POST` | `/api/admin/users` | `INFRA_IT_ADMIN` | **Tạo tài khoản mới**, gán đơn vị, vai trò, mật khẩu ban đầu, hạn `AUDITOR` (`BR-17`). |
| `POST` | `/api/admin/users/import` | `INFRA_IT_ADMIN` | **Bulk Import** danh sách cán bộ/giảng viên từ file Excel. |
| `POST` | `/api/admin/users/{id}/reset-password` | `INFRA_IT_ADMIN` | Đặt lại mật khẩu và bật `must_change_password = true`. |
| `PATCH` | `/api/admin/users/{id}/status` | `INFRA_IT_ADMIN` | Khóa / Mở khóa tài khoản (không xóa cứng để giữ Audit Trail). |
| `GET/POST/PUT/DELETE` | `/api/admin/delegations` (`/{id}`, `/candidates`) | `INFRA_IT_ADMIN`, `RECTOR` | Cấu hình, sửa, tải danh sách ứng viên & thu hồi Ủy quyền Hiệu trưởng ➔ Phó Hiệu trưởng (`BR-16`). |

### 4.2. Nhóm Cơ cấu Tổ chức, Danh mục, Định mức & Kho Tài sản

| Method | Endpoint | Roles cho phép | Mô tả & Quy tắc áp dụng |
| :--- | :--- | :--- | :--- |
| `GET/POST/PUT/DELETE` | `/api/org-units` (`/{id}`) | Read: All · Write: `INFRA_IT_ADMIN` | Quản trị Cây đơn vị đa tầng (`is_independent_accounting`), xóa an toàn có kiểm tra ràng buộc. |
| `POST` | `/api/org-units/restructure` | `INFRA_IT_ADMIN`, `RECTOR` | **Tái cơ cấu đơn vị (`WF-10`):** Sáp nhập/chia tách kèm Bulk Handover toàn bộ tài sản trong 1 Transaction. |
| `GET/POST/PUT/DELETE` | `/api/locations` (`/{id}`) | Read: All · Write: `INFRA_IT_ADMIN` | Quản trị 9 khu nhà chuẩn NTU (`G1`–`G8`, `NDN`) ➔ Phòng học / Lab (`is_shared_facility`). |
| `GET/POST/PUT/DELETE` | `/api/categories`, `/api/models`, `/api/quotas` (`/{id}`) | Read: All · Write: `INFRA_IT_ADMIN` | Danh mục 4 nhóm tài sản, Model (kèm `maintenance_interval_days`) & 4 nhóm Định mức (`BR-04`). |
| `GET/POST/PUT/DELETE` | `/api/assets` (`/{id}`) | Read: Scoped · Write: `INFRA_IT_ADMIN` | Full CRUD tài sản (tạo mới mặc định `IN_STOCK` — `BR-02`; cấm sửa trực tiếp `original_cost` — `BR-15`; chỉ xóa khi `IN_STOCK` chưa phát sinh chứng từ). |
| `GET` | `/api/assets/by-qr/{qrCode}` | Authenticated | Tra cứu nhanh tài sản khi quét QR trên Mobile (kiểm kê, báo sự cố, ra/vào cổng). |
| `POST` | `/api/assets/import` | `INFRA_IT_ADMIN` | **Bulk Import Excel** từ phần mềm quản lý hiện hành của NTU *(Điều 7.3)* có validate schema & preview lỗi. |
| `POST` | `/api/assets/{id}/allocate` | `INFRA_IT_ADMIN` | Cấp phát từ kho (`WF-02`): check định mức (`BR-04`), đổi `IN_USE`, ghi Audit (`BR-03`, `BR-14`). |
| `POST/DELETE` | `/api/assets/{id}/documents` | `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `UNIT_MANAGER` | Đính kèm/xóa hồ sơ pháp lý, bắt buộc chọn `physical_archive_unit_id` (`BR-22`). |
| `GET/POST/PUT/DELETE` | `/api/consumables`, `/api/consumables/{id}/dispose-expired` | `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `UNIT_MANAGER` | Full CRUD tồn kho 2 loại Vật tiêu hao & Hủy bỏ hàng hết hạn có xác nhận Tài chính (`BR-09`). |
| `GET/POST/PUT/DELETE` | `/api/licenses` (`/{id}`, `/assign`, `/assignments/{id}`) | `INFRA_IT_ADMIN`, `UNIT_MANAGER` | Full CRUD tài sản vô hình / Bản quyền phần mềm & gán/thu hồi Seat. |

### 4.3. Nhóm Vòng đời Nghiệp vụ (`WF-01` → `WF-09`)

| Method | Endpoint | Roles cho phép | Mô tả & Quy tắc áp dụng |
| :--- | :--- | :--- | :--- |
| `GET/POST/PUT/DELETE` | `/api/procurement-plans` (`/{id}`, `/advance`) | `UNIT_MANAGER`, `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `RECTOR` | Kế hoạch mua sắm/bảo trì năm (`WF-01`) theo `BudgetSource` & cảnh báo định mức (`BR-04`). |
| `GET/POST/PUT/DELETE` | `/api/transfers` (`/{id}`) | `UNIT_MANAGER`, `INFRA_IT_ADMIN` | Tạo/Sửa/Hủy phiếu điều chuyển Nội bộ (`WF-04A`) hoặc Liên ĐV (`WF-04B`); chặn cứng `BR-05` & khóa `payment_amount = 0`. |
| `POST` | `/api/transfers/{id}/approve` | `RECTOR` *(hoặc PHT ủy quyền)* | Phê duyệt điều chuyển liên đơn vị (`BR-16`). |
| `POST` | `/api/transfers/{id}/confirm-handover` | `INFRA_IT_ADMIN` | Xác nhận bàn giao trung tâm (`BR-03`), chuyển chủ sở hữu trong Transaction. |
| `POST` | `/api/assets/{id}/reclaim` | `INFRA_IT_ADMIN`, `RECTOR` | Thu hồi tài sản về Trường (`WF-05`), đổi `RECLAIMED` & khóa tháo dỡ (`BR-07`). |
| `GET/POST/PUT/DELETE` | `/api/maintenance-tickets` (`/{id}`, `/accept`, `/complete`, `/pdf`) | `STAFF`, `UNIT_MANAGER`, `INFRA_IT_ADMIN` | Full CRUD Phiếu đề nghị sửa chữa **`01/BTBDSC`** (`WF-03`), xuất PDF & gắn cờ `is_recovery_initiative`. |
| `GET/POST/PUT/DELETE` | `/api/disposals` (`/{id}`, `/approve`, `/complete`) | `UNIT_MANAGER`, `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `RECTOR` | Thanh lý/Bán/Tiêu hủy (`WF-06`): tự động phân luồng `500 triệu` (`BR-06`), sinh vật tư thu hồi phá dỡ (`BR-08`), quyết toán thu/chi bù. |
| `GET/POST/PUT/DELETE` | `/api/incidents` (`/{id}`, `/resolve`) | Report: **Mọi `STAFF`** · Resolve: `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `RECTOR` | Quét QR báo sự cố xuyên đơn vị (`BR-19`); xử lý mất/bất khả kháng/bồi thường hiện vật (`BR-20`). |
| `GET/POST/PUT/DELETE` | `/api/audit-sessions` (`/{id}`, `/scan`, `/reconcile`, `/pdf`) | `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `UNIT_MANAGER`, `RECTOR` | Kiểm kê QR mốc `01/01` / đột xuất (`WF-08`); duyệt ghi tăng/giảm Thừa/Thiếu (`BR-13`). |
| `POST` | `/api/assets/{id}/revaluations`, `/api/depreciation/run` | `FINANCE_STAFF`, `INFRA_IT_ADMIN`, `RECTOR` | Đánh giá lại giá trị (`BR-15`) & chạy tính khấu hao định kỳ Quý/Năm (`Điều 13.4`). |
| `GET/POST/PUT/DELETE` | `/api/usage-logs`, `/api/gate-passes` (`/{id}`) | Active Users / `GATE_SECURITY` | Full CRUD Nhật ký sử dụng thiết bị & Quét QR kiểm soát tài sản ra/vào cổng (`WF-09`). |
| `GET/POST/PUT/DELETE` | `/api/exploitation-contracts` (`/{id}`, `/extend`) | `INFRA_IT_ADMIN`, `RECTOR` | Full CRUD Đề án/Hợp đồng cho thuê (`BR-05`, `BR-10`, `BR-12`, `BR-18`). |

### 4.4. Nhóm Công khai 2 Cấp, Dashboard, Cảnh báo Thông minh & Xuất File

| Method | Endpoint | Roles cho phép | Mô tả & Quy tắc áp dụng |
| :--- | :--- | :--- | :--- |
| `GET` | `/api/public-disclosure/{formCode}` (`export/excel`, `export/pdf`) | Public / Authenticated | Dữ liệu động 4 mẫu `01/CKTS` → `04/CKTS` theo `year` & `unitId` (`BR-21`), lọc cứng **`is_state_secret = false`** (`BR-11`). |
| `GET/POST/PUT/DELETE` | `/api/regulations`, `/api/feedbacks` (`/{id}`, `/respond`) | Read/Submit: All · Manage: `INFRA_IT_ADMIN`, `RECTOR` | Full CRUD Thư viện Văn bản quy chế & Hộp thư Kiến nghị giám sát *(Điều 8.3.a, 12.9, 37.5)*. |
| `GET` | `/api/dashboard/overview` & `/api/dashboard/alerts` | Authenticated | Thống kê phân bổ, biến động **Quý (Q1–Q4) / Năm** (`Điều 13.5`), & **4 Cảnh báo thông minh** (`ALERT-01` → `ALERT-04`). |
| `GET` | `/api/audit-logs` | `AUDITOR`, `RECTOR`, `INFRA_IT_ADMIN`, `FINANCE_STAFF` | Tra cứu Audit Trail bất biến (`BR-14`) kèm đối chiếu JSON Trước/Sau. |
| `GET` | `/api/exports/excel/quarterly-report` & `/api/exports/pdf/party-report` | `AUDITOR`, `RECTOR`, `INFRA_IT_ADMIN`, `FINANCE_STAFF` | Xuất file tiếng Việt chuẩn (`ClosedXML`, `QuestPDF`): Báo cáo biến động Quý (Q1–Q4) & Gói Báo cáo giải trình Ban Giám hiệu, Đảng ủy. |

---

## 5. Ma trận Kiểm soát Truy cập theo Phạm vi Dữ liệu (Data Scoping RBAC)

| Vai trò | Phạm vi Đọc dữ liệu tài sản | Phạm vi Ghi / Phê duyệt |
| :--- | :--- | :--- |
| **`INFRA_IT_ADMIN`** | Toàn Trường *(trừ trường mật nếu không phân quyền)* | Quản trị `/admin/users`, danh mục, nhập kho, xác nhận bàn giao/điều chuyển, kiểm kê, công khai cấp Trường |
| **`RECTOR`** *(+ PHT ủy quyền)* | Toàn Trường | Phê duyệt kế hoạch, điều chuyển liên ĐV, thu hồi, thanh lý `< 500tr`, Đề án khai thác, ghi tăng/giảm kiểm kê |
| **`FINANCE_STAFF`** | Toàn Trường | Hạch toán nguyên giá, tính khấu hao, đánh giá lại, duyệt dự toán, ghi tăng/giảm sổ sách, hủy vật tiêu hao |
| **`UNIT_MANAGER`** | Chỉ tài sản thuộc **cây đơn vị của mình** (`unit_id` và đơn vị con) | Điều chuyển nội bộ, nhật ký sử dụng, gửi đề xuất mua sắm/sửa chữa/thanh lý; tự công khai nếu hạch toán độc lập |
| **`LAB_COORD`** | Toàn bộ tài sản thuộc nhóm Phòng thí nghiệm / Thực hành / NCKH | Giám sát tần suất sử dụng, tham mưu điều phối/quy hoạch thiết bị Lab |
| **`STAFF`** | Tài sản giao cho mình + Toàn bộ Cổng Công khai (`!is_state_secret`) | Báo hỏng nội bộ, **Quét QR báo sự cố xuyên đơn vị (`BR-19`)**, gửi kiến nghị giám sát |
| **`GATE_SECURITY`** | Thông tin cơ bản qua QR + Nhóm thiết bị PCCC/An ninh | Quét QR ghi nhận sổ tài sản ra/vào Trường (`GatePassLogs`) |
| **`AUDITOR`** | Toàn Trường (**Chỉ đọc `Read-only`** trong thời hạn `valid_from`→`valid_to`) | Chỉ ghi nhận `ComplianceFindings` (kiến nghị kiểm tra), cấm sửa/xóa dữ liệu tài sản |
