# Kế hoạch Đề tài: Xây dựng Ứng dụng Web Quản lý Tài sản, Thiết bị Trường ĐH Nha Trang

> **Trạng thái chốt thiết kế:** Đã chốt **Phương án A (`.NET 10 LTS / net10.0` + EF Core 10 + PostgreSQL + React Vite TS + TailwindCSS + shadcn/ui)**, mô hình quản trị **Cách 1 (Trang Admin `/admin/users` tập trung — không mở tự đăng ký)** và chuẩn hóa 100% nghiệp vụ theo **Quyết định số 686/QĐ-ĐHNT ngày 11/5/2026** ([`QUY_CHUAN_NGHIEP_VU_QD686.md`](QUY_CHUAN_NGHIEP_VU_QD686.md)).

---

## 1. Quyết định Tech Stack & Kiến trúc Hệ thống (Đã chốt Phương án A)

### 1.1. So sánh 2 phương án hàng đầu & Lý do chốt

| Tiêu chí | **Phương án A (ĐÃ CHỐT — `9.17 / 10`)** | Phương án B (`8.75 / 10`) |
| :--- | :--- | :--- |
| **Backend** | **C# 14 / ASP.NET Core `.NET 10 LTS` (`net10.0`) + EF Core 10** *(Microsoft LTS đến 14/11/2028; máy đã có sẵn runtime `10.0.5` stable)* | TypeScript / NestJS + Prisma ORM |
| **Frontend** | **React + Vite + TypeScript + TailwindCSS + shadcn/ui** *(Node `v24.19.0`)* | React + Vite + TypeScript + TailwindCSS + shadcn/ui |
| **Database** | **PostgreSQL** *(Docker Compose — Docker `29.8.0`)* + `JSONB` (GIN Index) | PostgreSQL *(Docker Compose)* + `JSONB` |
| **QR & Xuất biểu mẫu** | `html5-qrcode` (quét QR mobile web), **`QuestPDF` (PDF) + `ClosedXML` (Excel)** | `html5-qrcode`, `ExcelJS` + `PDFKit`/Puppeteer |
| **Hiệu suất & Tài nguyên** | **9.5 / 10** — Compiled C#/.NET 10 xử lý API, thống kê và xuất file nhanh, tốn ít RAM | 8.5 / 10 |
| **Độ khớp UML / OOP** | **9.5 / 10** — Class, Interface, Encapsulation, Inheritance ánh xạ thẳng sang Class Diagram | 8.5 / 10 |
| **Xuất PDF/Excel tiếng Việt** | **9.5 / 10** — `QuestPDF` + `ClosedXML` siêu nhẹ, xuất biểu mẫu `01–04/CKTS`, `01/BTBDSC` sắc nét | 8.0 / 10 |
| **Tốc độ AI code & FE–BE** | **8.5 / 10** — AI hỗ trợ C#/.NET 10 + EF Core 10 rất chuẩn | 9.5 / 10 |
| **Transaction & Database** | **9.0 / 10** — EF Core 10 + PostgreSQL mạnh cho Transaction bàn giao/kiểm kê & `JSONB` | 9.0 / 10 |
| **Dễ cài đặt & Demo Windows** | **9.0 / 10** — Chạy mượt trên Windows, đóng gói sạch bằng Docker Compose | 9.0 / 10 |

### 1.2. Nguyên tắc Kiến trúc & Quản trị Truy cập
- **Kiến trúc Backend:** **Clean Modular Monolith (4 lớp gọn):** `Presentation (React SPA)` ➔ `API (REST + JWT + RBAC)` ➔ `Application (Services/Workflows + Audit)` ➔ `Domain & Infrastructure (EF Core 10 + PostgreSQL)`. **Không dùng Redis, không Microservices, không CQRS phức tạp.**
- **Mô hình Quản trị Tài khoản (Cách 1 — Đã chốt):**
  - Chung **01 ứng dụng Web nội bộ** (không mở tự đăng ký công khai cho người ngoài/sinh viên).
  - Cổng `/login` chung hỗ trợ **Mã cán bộ/giảng viên (`MCB/MGV`)** và/hoặc Email `@ntu.edu.vn`.
  - Riêng **Admin (Phòng HT&CNTT)** có khu vực quản trị **`/admin/users`** để tạo tài khoản, gán vai trò/đơn vị, cấp/đặt lại mật khẩu (`must_change_password`), khóa/mở khóa tài khoản *(không xóa cứng)*, nhập danh sách tài khoản hàng loạt từ Excel, cấp quyền `AUDITOR` có thời hạn và cấu hình ủy quyền ký duyệt (`/admin/delegations`).
  - Cổng **Công khai tài sản công (`01–04/CKTS`)** tích hợp route riêng (`/cong-khai`), tự động ẩn tuyệt đối tài sản bí mật nhà nước (`BR-11`).
- **Kế thừa & Khắc phục Snipe-IT (`SNIPE_IT_CORE_ANALYSIS.md`):**
  - Học hỏi các pattern mạnh (`AssetModel` vs `Asset`, `home_location` vs `current_location`, Audit Trail tập trung) và sửa triệt để **8 lỗi thiết kế** (100% FK/Index, 1 REST API duy nhất, `JSONB` thay `ALTER TABLE`, 1 Enum `AssetStatus`, 100% DB Transaction, Audit Log tường minh trong Service Layer).
  - **Kỷ luật bản quyền (AGPL-3.0):** Viết mới 100% mã nguồn NTU; tuyệt đối không copy code/logo từ `snipe-it/` và loại bỏ `snipe-it/` khỏi bản nộp/repo cuối.

---

## 2. Chiến lược đồng bộ Quy chế NTU & Chờ tài liệu bổ sung từ Giảng viên

Đã tiếp nhận và chưng cất toàn văn **Quyết định số 686/QĐ-ĐHNT (11/5/2026)** vào [`QUY_CHUAN_NGHIEP_VU_QD686.md`](QUY_CHUAN_NGHIEP_VU_QD686.md) (v2.0 — 8 Role NTU, 4 nhóm tài sản, 10 luồng `WF`, 22 `BR`, 4 `ALERT`).

Để chủ động tiến độ trong lúc chờ giảng viên gửi thêm **8 Phụ lục (I → VIII)**, **mẫu Excel phần mềm hiện hành (Điều 7.3)** và **kết quả Google Form khảo sát**:
1. **Danh mục & Thông số động (Data-driven):** Cây đơn vị đa tầng, nhóm tài sản, tiêu chuẩn định mức và thuộc tính kỹ thuật `JSONB` đều quản trị động qua DB — không hardcode.
2. **Tách lớp Template Xuất/Nhập (Decoupled Export/Import):** Các biểu mẫu `01/CKTS`–`04/CKTS`, `01/BTBDSC`, Biên bản bàn giao/kiểm kê và trình Bulk Import tách thành lớp adapter riêng; khi có Phụ lục I–VIII bản gốc chỉ cần tinh chỉnh layout cột mà không ảnh hưởng lõi nghiệp vụ.

---

## 3. Lộ trình thực hiện theo Giai đoạn (Phase 0 → Phase 5 — Đồng bộ QĐ 686 v2.0)

### Phase 0: Khảo sát, Audit Tham chiếu & Chưng cất Nghiệp vụ *(Hoàn tất 95%)*
- `[x]` Audit mã nguồn Snipe-IT & rút trích 8 lỗi thiết kế ([`SNIPE_IT_CORE_ANALYSIS.md`](SNIPE_IT_CORE_ANALYSIS.md)).
- `[x]` Đọc toàn văn 24 trang QĐ 686/QĐ-ĐHNT & chưng cất SSOT v2.0 ([`QUY_CHUAN_NGHIEP_VU_QD686.md`](QUY_CHUAN_NGHIEP_VU_QD686.md)).
- `[x]` Chốt Tech Stack (**Phương án A — `.NET 10 LTS`**) & mô hình Trang Admin (`/admin/users` — **Cách 1**).
- `[ ]` *(Đang chờ thụ động — không chặn tiến độ)* Tiếp nhận phản hồi Google Form khảo sát & bộ Phụ lục I–VIII từ giảng viên (nếu có).

### Phase 1: Phân tích & Thiết kế Hướng đối tượng (UML + Relational ERD chuẩn QĐ 686) *(Hoàn tất 100%)*
- `[x]` Hoàn tất 4 tài liệu UML & ERD trong `docs/design/` (`01_USE_CASE_UML.md`, `02_BEHAVIOR_UML.md`, `03_CLASS_AND_ERD.md`, `04_ARCHITECTURE_AND_API_SPEC.md` — 31 bảng PostgreSQL, 19 sơ đồ Mermaid, đã đồng bộ 100% API Phase 2–5 & Full CRUD).

### Phase 2: Dựng nền tảng, Xác thực, Trang Admin `/admin/users` & Cơ cấu Tổ chức *(Hoàn tất 100%)*
- `[x]` Clean Modular Monolith 4 lớp (`net10.0`), PostgreSQL 16 + EF Core 10 Migrations + Seed Data NTU (`G1–G8`, `NDN`).
- `[x]` JWT + Refresh Token, đăng nhập `MCB/MGV` & Email, đổi mật khẩu lần đầu, Trang Admin `/admin/users` (CRUD, khóa/mở khóa, Bulk Import Excel, `AUDITOR` có thời hạn) và `/admin/delegations` (`BR-16`).

### Phase 3: Lõi Quản lý Tài sản, Vòng đời (WF-01→06, WF-10) & Đồng bộ Dữ liệu *(Hoàn tất 100%)*
- `[x]` CRUD 4 nhóm tài sản (`JSONB` GIN Index, tự sinh QR, thêm nhanh Dòng thiết bị inline), `QuotaStandards`, Vật tiêu hao (`BR-09`), Bản quyền phần mềm, Full CRUD + xóa an toàn toàn hệ thống.
- `[x]` Trọn bộ `WF-01`→`WF-06`, `WF-10` bọc Transaction + AuditLog (`BR-01`→`BR-15`, `BR-18`, `BR-20`, `BR-22`) & Bulk Import Excel tài sản cũ.

### Phase 4: Vận hành QR Mobile, Bảo trì, Cổng Công khai & Xuất Biểu mẫu *(Hoàn tất 100%)*
- `[x]` Bảo trì `01/BTBDSC` + PDF, Báo sự cố QR xuyên ĐV (`BR-19`, `BR-20`), Kiểm kê QR Mobile mốc `01/01` + PDF (`BR-13`), Nhật ký sử dụng & Sổ ra/vào cổng, Hợp đồng khai thác/cho thuê (`BR-05`, `BR-10`, `BR-12`, `BR-18`).
- `[x]` Cổng Công khai 2 cấp `01–04/CKTS` ẩn 100% tài sản bí mật (`BR-11`, `BR-21`), Thư viện văn bản & Hộp thư kiến nghị, Xuất PDF/Excel tiếng Việt (`QuestPDF` + `ClosedXML`).

### Phase 5: Dashboard Thông minh, Khấu hao Định kỳ, Xuất Báo cáo Đảng ủy & Bàn giao *(Hoàn tất 100%)*
- `[x]` **Dashboard Điều hành & 4 Cảnh báo Thông minh (`ALERT-01` → `ALERT-04`):** `GET /api/dashboard/overview`, `GET /api/dashboard/alerts`, phân bổ theo Đơn vị/Trạng thái/Nguồn vốn, **Báo cáo biến động Hằng Quý (Q1–Q4)** (`Điều 13.5`).
- `[x]` **Khấu hao định kỳ (`Điều 13.4`):** `POST /api/depreciation/run` tự động bỏ qua `IsPhysicalInventoryOnly` & `IsPendingAccountingValuation`, ghi `AuditLog`.
- `[x]` **Xuất báo cáo lãnh đạo:** Excel biến động Quý (`GET /api/exports/excel/quarterly-report`) & PDF giải trình Ban Giám hiệu & Đảng ủy (`GET /api/exports/pdf/party-report`).
- `[x]` **Kiểm chứng hoàn tất:** **26/26** Integration Tests PASS (`dotnet test`), `dotnet build -c Release` **0 lỗi**, `npm run build` **0 lỗi**, Live Chrome Desktop (`1440x900`) + Mobile (`390x844`) **0 lỗi console**; đã đồng bộ `docs/design/04_ARCHITECTURE_AND_API_SPEC.md`.
- `[!]` **Bàn giao sạch (AGPL-3.0):** Loại trừ thư mục tham khảo `snipe-it/` khi nén nộp bài hoặc đẩy Git public.
