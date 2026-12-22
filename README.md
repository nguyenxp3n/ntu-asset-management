# Hệ thống Quản lý Tài sản & Thiết bị Công — Trường Đại học Nha Trang (NTU)

Ứng dụng web quản lý tài sản, thiết bị công cho **Trường Đại học Nha Trang**, xây dựng chuẩn hóa theo **Quyết định số 686/QĐ-ĐHNT (11/05/2026)** và quy trình thực tế **`qlts.ntu.edu.vn` (`HDSD_QuanLyTaiSan.docx`)**.

---

## 🚀 Chạy nhanh từ A–Z bằng Docker (Clone về là chạy, không cần làm thêm gì)

> **Yêu cầu duy nhất:** Máy đã cài **Docker Desktop** (đang bật *Running*) và **Git**.  
> Không cần cài .NET SDK, Node.js hay PostgreSQL trên máy.

### Bước 1: Clone mã nguồn
```bash
git clone https://github.com/nguyenxp3n/ntu-asset-management.git
cd ntu-asset-management
```

### Bước 2: Khởi chạy toàn bộ hệ thống (Database + Backend + Frontend)
```bash
docker compose up -d --build
```
*(Lần đầu tải image và build mất khoảng 2–4 phút. Hệ thống sẽ **tự động tạo database**, **chạy EF Core Migrations** và **seed sẵn dữ liệu mẫu**.)*

### Bước 3: Mở trình duyệt & trải nghiệm
| Thành phần | Địa chỉ |
| :--- | :--- |
| **Giao diện Web (Frontend)** | http://localhost:3000 |
| **Cổng Công khai `01–04/CKTS` (không cần đăng nhập)** | http://localhost:3000/cong-khai-public |
| **Backend REST API Health Check** | http://localhost:5000/api/health |
| **PostgreSQL 16 (nếu cần xem DB ngoài)** | `localhost:5433` (`ntu_asset_db` / `ntu_admin` / `NtuAsset@2026`) |

### Bước 4: Tài khoản đăng nhập mẫu (Mật khẩu chung: `Ntu@2026`)
| Mã cán bộ | Vai trò | Quyền chính |
| :--- | :--- | :--- |
| **`ADMIN01`** | Quản trị HT&CNTT | Toàn quyền, quản trị `/admin/users`, nhập lô tài sản, xác nhận bàn giao |
| **`HT001`** | Hiệu trưởng (`RECTOR`) | Phê duyệt liên đơn vị, thanh lý, hợp đồng khai thác, ủy quyền BGH |
| **`PHT001`** | Phó Hiệu trưởng | Nhận ủy quyền ký duyệt thay Hiệu trưởng (`BR-16`) |
| **`TC001`** | Phòng Tài chính | Đánh giá lại nguyên giá, chốt kiểm kê (`BR-13`), xem Audit Trail |
| **`TDV_CNTT`** | Trưởng Khoa CNTT | Quản lý tài sản, lập biên bản điều chuyển & gán nhân sự cấp đơn vị |
| **`GV001`** | Giảng viên (`STAFF`) | Xem tài sản, báo sự cố QR xuyên đơn vị (bị chặn `403` ở `/admin/*`) |
| **`TT001`** | Tổ kiểm tra nội bộ (`AUDITOR`) | Chỉ đọc phục vụ thanh tra, xem Audit Trail có thời hạn |

### Bước 5: Dừng hoặc reset hệ thống
```bash
# Dừng (giữ nguyên dữ liệu)
docker compose down

# Dừng và xóa sạch dữ liệu để seed lại từ đầu
docker compose down -v
```

---

## 🛠️ Công nghệ & Kiến trúc

- **Backend:** C# / **ASP.NET Core 10 LTS** (`net10.0`), Clean Modular Monolith 4 lớp (`Domain`, `Application`, `Infrastructure`, `Api`), Entity Framework Core 10, JWT + Refresh Token, `ClosedXML` (Excel), `QuestPDF` (PDF), khung **SSO/OIDC** (`GET /api/auth/sso/config`, `POST /api/auth/sso/callback`).
- **Frontend:** **React 19 + TypeScript + Vite + Tailwind CSS v4**, `Axios`, `lucide-react`, `qrcode`, `html5-qrcode`, đóng gói bằng **Nginx** (reverse proxy `/api/` → `backend:8080`).
- **Database:** **PostgreSQL 16** (`ntu_asset_db`, tự động migrate khi Backend khởi động).
- **CI/CD:** **GitHub Actions** ([`.github/workflows/ci-cd.yml`](.github/workflows/ci-cd.yml)) tự động chạy:
  1. Build & chạy toàn bộ **63 integration tests** (`.NET 10 Release`).
  2. Type-check & production build Frontend (`tsc -b && vite build`).
  3. Kiểm tra `docker compose config` và build cả 2 Docker image (`backend`, `frontend`).

---

## 📚 Tính năng chính

1. **Tổng quan & 4 Cảnh báo thông minh (`/`):** KPI, biểu đồ phân bổ, biến động Quý Q1–Q4, chạy khấu hao định kỳ (`Điều 13.4`), `ALERT-01`→`ALERT-04`, xuất Excel Biến động Quý & PDF Báo cáo Đảng ủy.
2. **Hồ sơ Tài sản Lô ↔ Phiên bản (`/assets`):** Nhập lô tự sinh mã `.01→.N`, 2 tab *Tài sản đơn vị (theo lô)* & *Tài sản theo mã*, bộ lọc chuẩn NTU (Phiếu nhập, Năm mua, Đơn vị, Bộ phận SD, Loại nhóm TS, Loại TS, Trạng thái, Sắp xếp, Phân trang), 2 nút xuất Excel, đồng bộ Excel hàng loạt, mã QR & Đánh giá lại (`BR-15`).
3. **Điều chuyển & Tái cơ cấu (`/transfers`):** Biên bản điều chuyển nội bộ nhiều tài sản bằng checkbox, gán nhân sự hàng loạt (dùng `/api/transfers/assignable-users` cho cả `UNIT_MANAGER`), Khóa cập nhật (`422 MINUTE_LOCKED`), Upload/Download biên bản ký (`PDF/PNG/JPG`), nút `(i)` nhân sự QLTS đơn vị, Tái cơ cấu `WF-10`.
4. **Thanh lý & Mua sắm năm (`/disposals`):** Phân cấp thanh lý ≥ 500 triệu trình Bộ GD&ĐT (`BR-06`), sinh vật tư thu hồi sau phá dỡ (`BR-08`).
5. **Tiêu hao, Phần mềm & Định mức (`/inventory`):** 2 loại vật tiêu hao (`BR-09`), bản quyền phần mềm, 4 nhóm định mức (`QĐ 15/2025`), Danh mục & Dòng thiết bị.
6. **Bảo trì (`01/BTBDSC`) & Sự cố QR (`/maintenance`):** Xuất PDF mẫu `01/BTBDSC`, báo sự cố QR xuyên đơn vị (`BR-19`), bồi thường hiện vật liên kết `ReplacesAssetId` (`BR-20`).
7. **Kiểm kê QR & Hàng loạt (`/audit-qr`):** Tiến độ `x/y` (%), quét QR camera, lọc trong đợt, tích checkbox cập nhật hàng loạt `Có` / `Hư hỏng` / `Thiếu` + Ghi chú kiểm kê, chốt đối chiếu `BR-13`, **xuất PDF & xuất Excel gửi Phòng KHTC**.
8. **Nhật ký SD, Cổng & Cho thuê (`/operations`):** Nhật ký sử dụng, sổ ra/vào cổng bằng QR, hợp đồng cho thuê/liên kết (`BR-05`, `BR-10`, `BR-12`, `BR-18`).
9. **Cổng Công khai `01–04/CKTS` (`/cong-khai`, `/cong-khai-public`):** 2 cấp (Toàn trường / ĐV hạch toán độc lập `BR-21`), lọc cứng ẩn tài sản bí mật Nhà nước (`BR-11`), xuất Excel/PDF, Thư viện văn bản & Hộp thư kiến nghị.
10. **Đơn vị & Địa điểm NTU (`/organization`):** Cây cơ cấu tổ chức & sơ đồ `G1`–`G8` + `NDN` (Nhà Đa năng).
11. **Quản trị (`/admin/users`, `/admin/delegations`, `/audit-logs`):** Cấp/reset/khóa tài khoản, import Excel cán bộ, ủy quyền ký duyệt BGH (`BR-16`), `AUDITOR` có thời hạn (`BR-17`), Audit Trail bất biến (`BR-14`).

---

## ⚙️ Cấu hình SSO/OIDC & Biến môi trường (tùy chọn)

Mọi cấu hình mặc định đã sẵn sàng trong `docker-compose.yml`. Khi triển khai thực tế tại trường (hoặc đổi secret/port), sao chép `.env.example` thành `.env` và chỉnh:
- `JWT_SECRET_KEY`: chuỗi bí mật ≥ 32 ký tự.
- `SEED_DEMO_DATA`: đặt `false` trên môi trường production thật.
- `SSO_ENABLED=true`, `SSO_AUTHORITY`, `SSO_CLIENT_ID`, `SSO_AUTHORIZE_URL`: kết nối OIDC từ `canbo.ntu.edu.vn` (chỉ cho phép tài khoản đã được cấp trong `/admin/users`).

---

## 💻 Chạy local không dùng Docker (dành cho dev)

```powershell
# 1. Backend API (cần PostgreSQL 16 đang chạy)
cd backend/src/NtuAsset.Api
dotnet run --launch-profile http

# 2. Frontend Vite
cd frontend
npm install
npm run dev
```

## 📁 Cấu trúc thư mục

```text
├── .github/workflows/ci-cd.yml   # Pipeline CI/CD GitHub Actions
├── backend/                      # ASP.NET Core 10 LTS API + Dockerfile + Integration Tests
├── frontend/                     # React + Vite + TypeScript + Nginx + Dockerfile
├── docs/design/                  # Bộ tài liệu phân tích UML, ERD & đặc tả API
├── docker-compose.yml            # Khởi chạy trọn bộ Postgres + Backend + Frontend
├── QUY_CHUAN_NGHIEP_VU_QD686.md  # Đặc tả 8 vai trò, 10 WF, 22 BR, 4 ALERT từ QĐ 686
├── KE_HOACH_DE_TAI.md            # Kế hoạch & lộ trình xây dựng hệ thống
└── README.md                     # Tài liệu hướng dẫn A–Z
```

---

## 👤 Thông tin sinh viên thực hiện

- **Họ và tên:** Hoàng Chiếm Nguyên
- **Lớp:** 65.TTQL-2
- **MSSV:** 65132292
- **Giảng viên hướng dẫn:** Nguyễn Đình Hưng
- **Trường:** Đại học Nha Trang
