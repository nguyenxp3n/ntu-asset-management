# QUY CHUẨN NGHIỆP VỤ QUẢN LÝ, SỬ DỤNG TÀI SẢN CÔNG — TRƯỜNG ĐẠI HỌC NHA TRANG (v2.0)

> **Mục đích tài liệu:** Chưng cất và quy chuẩn hóa **100% nội dung (6 Chương, 37 Điều)** từ văn bản chính thức của Trường Đại học Nha Trang thành **Nguồn chân lý duy nhất (Single Source of Truth — SSOT)** phục vụ trực tiếp cho việc thiết kế UML, Cơ sở dữ liệu (ERD), phân quyền (RBAC), luồng nghiệp vụ (Backend Business Rules), động cơ cảnh báo thông minh và hệ thống biểu mẫu báo cáo của ứng dụng Web Quản lý tài sản, thiết bị NTU.
>
> **Nguồn trích xuất trực tiếp:** [`qd-686-quy-che-qlsd-tai-san-cong-cua-truong-dhnt-pdf.pdf`](qd-686-quy-che-qlsd-tai-san-cong-cua-truong-dhnt-pdf.pdf) (24 trang: Trang 1–23 là Quyết định & 37 Điều Quy chế; Trang 24 trắng; chưa đính kèm 8 Phụ lục).
>
> **Định hướng triển khai đã chốt:** **Option 2 — Operational Core + Smart Regulation Engine** (Lõi quản lý vòng đời tài sản + QR Kiểm kê + Đồng bộ dữ liệu + Động cơ cảnh báo tuân thủ QĐ 686; các nghiệp vụ tài chính/khai thác chuyên sâu giữ ở mức quản lý hồ sơ gọn kích hoạt rule cứng).

---

## 1. Thông tin pháp lý & Hồ sơ văn bản

| Thuộc tính | Nội dung chuẩn theo văn bản gốc |
| :--- | :--- |
| **Tên văn bản** | Quyết định ban hành Quy chế Quản lý, sử dụng tài sản công của Trường Đại học Nha Trang |
| **Số hiệu & Ngày ban hành** | Số **686/QĐ-ĐHNT**, ngày **11 tháng 5 năm 2026** |
| **Người ký** | Hiệu trưởng **Quách Hoài Nam** *(theo đề nghị của Trưởng phòng Hạ tầng và Công nghệ thông tin)* |
| **Nơi nhận / Báo cáo** | Đảng ủy *(để báo cáo)*, Ban Giám hiệu *(để chỉ đạo)*, Các đơn vị & VC, NLĐ *(để thực hiện)*, Lưu: VT, HTCN |
| **Cấu trúc văn bản** | **6 Chương, 37 Điều** (kèm dẫn chiếu **Phụ lục I → VIII**) |
| **Văn bản bị thay thế** *(Điều 2 QĐ)* | - QĐ số 1268/QĐ-ĐHNT ngày 26/11/2021 (Quy chế QL&SD TSC cũ)<br>- QĐ số 1339/QĐ-ĐHNT ngày 15/9/2023 (Quy trình thanh lý tài sản)<br>- QĐ số 1472/QĐ-ĐHNT ngày 05/10/2023 (Quy trình điều chuyển tài sản nội bộ) |
| **Căn cứ pháp lý chính** | - Luật Giáo dục đại học ngày 10/12/2025<br>- Luật Quản lý, sử dụng tài sản công (21/6/2017; sửa đổi 25/6/2025)<br>- Nghị định 186/2025/NĐ-CP ngày 01/7/2025; Thông tư 120/2025/TT-BTC ngày 18/12/2025<br>- QĐ 15/2025/QĐ-TTg ngày 14/6/2025 (Tiêu chuẩn, định mức máy móc, thiết bị)<br>- QĐ 5578/QĐ-BGDĐT (26/12/2018) & QĐ 1521/QĐ-BGDĐT (03/6/2025) về phân cấp QL&SD TSC<br>- QĐ 100/QĐ-ĐHNT ngày 22/01/2026 (Nhiệm vụ, quyền hạn các đơn vị thuộc & trực thuộc NTU) |
| **Cơ sở xây dựng phần mềm** | **Điều 12 Khoản 10:** Giao Phòng HT&CNTT *"Xây dựng và vận hành phần mềm quản lý tài sản, lập hệ thống sổ sách, biểu mẫu theo quy định và hướng dẫn các đơn vị, cá nhân thực hiện."*<br>**Điều 7 Khoản 3:** Xác nhận Trường đang có *"Hệ thống phần mềm quản lý tài sản hiện hành"* → Web mới bắt buộc có **Bulk Import/Export Excel** để kế thừa & đồng bộ dữ liệu cũ. |

---

## 2. Phạm vi điều chỉnh, Đối tượng & Thuật ngữ cốt lõi

### 2.1. Phạm vi & Đối tượng áp dụng *(Điều 1)*
- **Trong phạm vi:** Quản lý, sử dụng, khai thác, xử lý, thống kê, kế toán, kiểm kê, đánh giá lại và chế độ báo cáo đối với tài sản công (hiện vật, giá trị, tài nguyên và tài sản vô hình) của Trường ĐH Nha Trang.
- **Loại trừ *(Điều 1.1.b & Điều 17.8)*:**
  - Tiền thuộc ngân sách nhà nước và các quỹ tài chính nhà nước ngoài ngân sách *(theo Quy chế Quản lý tài chính riêng)*.
  - Mua sắm dịch vụ phục vụ hoạt động của Nhà trường *(không hạch toán nhầm vào danh mục tài sản, chỉ ghi nhận là chi phí bảo trì/vận hành nếu gắn với tài sản)*.
- **Đối tượng sử dụng hệ thống *(Điều 1.2)*:**
  - Các **đơn vị thuộc Trường** (Khoa, Phòng, Trường chuyên ngành, Viện...) và **đơn vị trực thuộc Trường** (bao gồm đơn vị hạch toán độc lập — *Điều 10.3.b, 13.2*).
  - **Viên chức và Người lao động (VC, NLĐ)** của Nhà trường.
  - Tổ kiểm tra nội bộ, Ban Thanh tra nhân dân và các tổ chức/cá nhân liên quan.
  - *Ràng buộc đối tượng:* Hệ thống là cổng nội bộ dành cho cán bộ, giảng viên, đơn vị; **không mở tài khoản cho sinh viên**.

### 2.2. Giải thích thuật ngữ chuẩn hóa *(Điều 2)*
1. **Tài sản công:** Tài sản thuộc sở hữu toàn dân do Nhà nước đại diện chủ sở hữu, giao cho Trường phục vụ quản lý, cung cấp dịch vụ công; bao gồm kết cấu hạ tầng, đất đai, máy móc, thiết bị, tài nguyên, tài sản vô hình...
2. **Cơ sở hoạt động sự nghiệp:** Đất, nhà làm việc, công trình sự nghiệp và tài sản gắn liền với đất phục vụ quản lý và giáo dục đào tạo.
3. **Nguồn lực tài chính từ tài sản công:** Tổng hợp khả năng khai thác từ TSC nhằm tạo nguồn tài chính phục vụ hoạt động của Trường.
4. **Đấu giá / Bán trực tiếp tài sản công:** Hình thức trả giá ($\ge 2$ người tham gia) hoặc niêm yết giá / chỉ định người mua theo quy định pháp luật.
5. **Cho thuê / Liên doanh, liên kết:** Sử dụng TSC chưa dùng hết công suất (hoặc đầu tư không từ NSNN) để cho thuê hoặc hợp tác kinh doanh có thời hạn theo Đề án được phê duyệt.

---

## 3. Phân cấp tổ chức & Ma trận Vai trò — Quyền hạn (RBAC)

### 3.1. Cơ cấu tổ chức đa tầng *(Điều 6, 10.3.b, 12.7, 13.2)*
Bảng `OrganizationUnits` bắt buộc thiết kế dạng **cây tự tham chiếu (`parent_unit_id`)** thay vì danh sách phẳng 1 cấp:
- **Cấp 0:** Trường Đại học Nha Trang.
- **Cấp 1:** Trường chuyên ngành / Khoa / Viện / Trung tâm / Phòng chức năng / Đơn vị trực thuộc.
- **Cấp 2:** Bộ môn / Phòng thí nghiệm, thực hành / Tổ chuyên môn.
- **Thuộc tính phân biệt bắt buộc:** `is_independent_accounting` *(boolean)* — đánh dấu **Đơn vị trực thuộc hạch toán độc lập** *(Điều 13.2)*, cho phép đơn vị này có không gian tự đăng tải **Công khai tài sản công (`01–04/CKTS`) riêng** trong phạm vi đơn vị *(Điều 10.3.b)* và quản lý mua sắm riêng dưới sự giám sát của Phòng Tài chính.

### 3.2. Ma trận 8 Vai trò chuẩn NTU *(Chương II — Điều 11–15)*

| Mã Role (Web) | Thực thể / Chức danh theo QĐ 686 | Căn cứ Điều khoản | Trách nhiệm & Quyền hạn chính trên Hệ thống Web |
| :--- | :--- | :--- | :--- |
| `RECTOR` | **Hiệu trưởng / Phó Hiệu trưởng** (Ban Giám hiệu) | Điều 6.1.a, Điều 11, Điều 28.3.b | - Phê duyệt kế hoạch mua sắm, sửa chữa, bảo dưỡng hằng năm; duyệt giao tài sản, thu hồi, điều chuyển liên đơn vị.<br>- Phê duyệt thanh lý `< 500 triệu VNĐ` (hoặc xác nhận trình Bộ GD&ĐT nếu `>= 500 triệu`).<br>- Duyệt Đề án cho thuê/liên kết; quyết định ghi tăng/giảm sau kiểm kê.<br>- **Cơ chế Ủy quyền (`ApproverDelegation` — Điều 11.2.a):** Hiệu trưởng có thể ủy quyền ký duyệt từng mảng cho Phó Hiệu trưởng theo thời hạn cụ thể.<br>- Xuất gói báo cáo giải trình gửi **Đảng ủy** *(Điều 11.1.d)*. |
| `INFRA_IT_ADMIN` | **Phòng Hạ tầng và Công nghệ thông tin (HT&CNTT)** | Điều 5.2, 6.1.b, 10.3.a, 12, 16.2 | - **Đầu mối chủ trì vận hành phần mềm**, danh mục, thư viện văn bản quy chế & 4 nhóm tiêu chuẩn định mức.<br>- Tiếp nhận tài sản mua sắm/tài trợ vào kho; xác nhận biên bản bàn giao, điều chỉnh sổ tài sản trên phần mềm.<br>- Thẩm định đề xuất mua sắm/sửa chữa năm; tiếp nhận Phiếu `01/BTBDSC` & báo cáo sự cố xuyên đơn vị *(Điều 30.3)*.<br>- Chủ trì bảo trì/chống xuống cấp; tham mưu điều chuyển liên đơn vị, thu hồi, thanh lý, xử lý mất/hủy hoại.<br>- **Đầu mối chủ trì kiểm kê hằng năm**, đăng tải công khai cấp Trường & tổng hợp kiến nghị phản ánh *(Điều 37.5)*. |
| `FINANCE_STAFF` | **Phòng Tài chính** | Điều 6.1.b, 13, 17.3, 30.1.b, 34.3 | - Quản lý sổ kế toán tài sản, hạch toán nguyên giá, nguồn vốn, định giá tài sản chưa hạch toán *(Điều 33.1.c)*.<br>- **Tính khấu hao tài sản** định kỳ & cập nhật lịch sử đánh giá lại tài sản.<br>- Tổng hợp nhu cầu mua sắm/sửa chữa, lập dự toán kinh phí trình Hiệu trưởng.<br>- Phối hợp kiểm kê, chốt đối chiếu biến động giá trị & số lượng **hằng quý (Q1–Q4) và hằng năm** *(Điều 13.5)*.<br>- Thực hiện ghi tăng (TS thừa kiểm kê) và ghi giảm (TS mất/hủy hoại/thiếu bất khả kháng). |
| `LAB_COORD` *(Quyền mở rộng)* | **Trung tâm NC&PT Công nghệ cao (NC&PTCNC)** | Điều 6.1.b, Điều 12.7 | - Phối hợp Phòng HT&CNTT, trường chuyên ngành & các khoa quy hoạch, theo dõi nhóm tài sản phòng thí nghiệm, thực hành và thiết bị NCKH *(có thể gán kèm quyền `LAB_OVERSIGHT`)*. |
| `UNIT_MANAGER` | **Trưởng đơn vị** (Khoa, Phòng, Viện, Trung tâm, Trường chuyên ngành) | Điều 6.2, 10.3.b, 15.1, 26.3, 36.3 | - Quản lý toàn bộ tài sản thuộc phạm vi đơn vị *(chịu trách nhiệm nếu để tài sản ngoài sổ sách)*; phân công cho bộ phận/cá nhân.<br>- **Tổng hợp, cập nhật tần suất sử dụng vào Nhật ký sử dụng thiết bị.**<br>- **Tự quyết định điều chuyển nội bộ trong đơn vị** (tự động gửi thông báo đến Phòng HT&CNTT & Phòng Tài chính).<br>- Lập kế hoạch mua sắm/bảo trì năm; xác nhận báo hỏng từ VC/NLĐ; gửi Phiếu `01/BTBDSC`, đề xuất thanh lý/điều chuyển.<br>- Tự công khai `01–04/CKTS` cấp đơn vị *(nếu là đơn vị trực thuộc)*. |
| `STAFF` | **Viên chức, Người lao động (VC, NLĐ)** | Điều 6.2, 8, 15.2, 30.3 | - Xem tài sản được giao cá nhân/phòng; thực hiện/phối hợp vệ sinh, bảo dưỡng định kỳ theo nhắc lịch NSX *(Điều 15.2.d)*.<br>- Báo cáo tình trạng sử dụng/hư hỏng cho Trưởng đơn vị; **quét QR báo cáo bất thường/mất mát xuyên đơn vị** *(Điều 30.3)*.<br>- Xem Cổng **Công khai tài sản công** (trừ bí mật NN) & gửi **ý kiến/kiến nghị giám sát** *(Điều 8.3.a, 15.2.c)*. |
| `GATE_SECURITY` | **Văn phòng Trường** (Bảo vệ / Kiểm soát an ninh) | Điều 14 | - Lập **sổ ghi chép, kiểm soát tài sản công mang ra/vào Trường** bằng quét QR *(Điều 14.2)*.<br>- Theo dõi lịch kiểm định/bảo trì thiết bị **PCCC & An ninh** chống trộm cắp, cháy nổ *(Điều 14.1)*. |
| `AUDITOR` | **Tổ kiểm tra nội bộ / Ban Thanh tra nhân dân** | Điều 4.7, 8.3.c, 11.1.d | - Quyền **chỉ đọc (`Read-only`)** toàn bộ sổ sách, Audit Trail, biên bản kiểm kê, hồ sơ thanh lý.<br>- Hỗ trợ cấp quyền **theo thời hạn đợt kiểm tra (`valid_from` → `valid_to`)** đối với Tổ kiểm tra nội bộ thành lập hằng năm; ghi nhận biên bản kiến nghị/phát hiện kiểm tra (`ComplianceFindings`). |

### 3.3. Cơ chế Quản trị Tài khoản & Truy cập (`/admin/users` — Cách 1 đã chốt)
Hệ thống hoạt động theo mô hình **01 ứng dụng Web nội bộ thống nhất, phân quyền hiển thị theo vai trò (Role-based UI & API Guard)**:
- **Không mở chức năng Tự đăng ký (Public Sign-up):** Toàn bộ tài khoản được cấp phát tập trung bởi **Admin / Phòng HT&CNTT (`INFRA_IT_ADMIN`)** tại phân hệ **Quản trị hệ thống (`/admin/users`)** *(người dùng không đủ quyền truy cập URL quản trị bị chặn cứng HTTP `403 Forbidden`)*.
- **Đăng nhập:** Chung một cổng `/login` hỗ trợ **Mã cán bộ / Mã giảng viên (`MCB/MGV`)** và/hoặc Email `@ntu.edu.vn` + Mật khẩu *(băm an toàn bằng `PasswordHasher` chuẩn ASP.NET Core / BCrypt)*.
- **Chức năng bắt buộc tại `/admin/users`:**
  1. **Tạo tài khoản đơn lẻ:** Nhập `MCB/MGV`, Họ tên, Email, Đơn vị công tác, chọn Role trong 8 vai trò NTU, cấp mật khẩu ban đầu *(hoặc tự sinh mật khẩu ngẫu nhiên)*, hỗ trợ cờ **`must_change_password = true`** *(bắt buộc đổi mật khẩu ở lần đăng nhập đầu tiên)*.
  2. **Nhập hàng loạt từ Excel (Bulk Import Users):** Tạo nhanh danh sách cán bộ/giảng viên theo từng Khoa/Phòng.
  3. **Đặt lại mật khẩu (Reset Password) & Khóa/Mở khóa (`is_active`):** Khi cán bộ nghỉ việc/chuyển công tác chỉ **khóa đăng nhập**, **tuyệt đối không xóa cứng** bản ghi user để bảo toàn toàn vẹn lịch sử bàn giao & Audit Trail.
  4. **Cấp quyền `AUDITOR` theo đợt (`valid_from` → `valid_to`)** và **Quản lý Ủy quyền ký duyệt (`/admin/delegations`)**.
  5. **Tài khoản Admin khởi tạo (Seed Data):** Cấp sẵn tài khoản quản trị mặc định (vd: `ADMIN01`) khi khởi tạo hệ thống để vận hành và cấp phát tài khoản cho toàn Trường.

---

## 4. Phân loại Tài sản, Định mức, Nguồn hình thành & Yêu cầu Dữ liệu

### 4.1. Phân loại Tài sản chuẩn NTU *(Điều 4.3, 7.1, 18)*

| Nhóm chính (`AssetClass`) | Phân loại chi tiết theo QĐ 686 | Đặc thù quản lý trên Web |
| :--- | :--- | :--- |
| **1. Tài sản hữu hình** *(Điều 7.1.a)* | Nhà làm việc, giảng đường, KTX, phòng thí nghiệm/thực hành, vật kiến trúc & TS gắn liền đất; Phương tiện vận tải (xe ô tô); Máy móc, trang thiết bị (bao gồm thiết bị CNTT, PCCC); TS hữu hình khác | Định danh từng đơn vị (`asset_code`, mã QR riêng); tách `AssetModel` vs `Asset`; thông số kỹ thuật động lưu `JSONB` (cấu hình IT/IP/MAC, biển số xe, diện tích, hạn kiểm định PCCC...). |
| **2. Tài sản vô hình** *(Điều 7.1.b)* | Quyền sử dụng đất, giá trị thương hiệu, quyền SHTT, **phần mềm ứng dụng, cơ sở dữ liệu**, TS vô hình khác | Quản lý vòng đời bản quyền/hợp đồng (`license_key`, số seat, ngày hết hạn, văn bằng bảo hộ/QSDĐ). |
| **3. Vật tiêu hao** *(Điều 18)* | Nguyên nhiên liệu, thuốc, sinh phẩm, vật tư, vật liệu, văn phòng phẩm... | Quản lý theo **tồn kho + lô + `expiry_date`**. Phân tách bằng cờ **`is_consumed_on_use`** *(Điều 18.3)*:<br>- `true` *(mất đi khi dùng)*: dùng hết trừ kho thẳng; dùng chưa hết mà hết hạn → **hủy bỏ**.<br>- `false` *(không mất đi khi dùng)*: hết hạn/hết giá trị sử dụng → Phòng HT&CNTT + Phòng Tài chính thực hiện **hủy bỏ**. |
| **4. Tài sản là Tài nguyên** *(Điều 4.3)* | Tài nguyên, đất đai quản lý theo hiện vật & quy hoạch | Gắn cờ **`is_physical_inventory_only = true`**: thống kê, kiểm kê chủ yếu theo hiện vật & quy hoạch, không áp dụng khấu hao máy móc thông thường. |

### 4.2. Nguồn hình thành (`FundingSource` — Điều 7.2) & Nguồn kinh phí (`BudgetSource` — Điều 11.1.c)
- **4 Nguồn hình thành tài sản (`FundingSource`):**
  1. `STATE_ASSIGNED`: Nhà nước giao quản lý, sử dụng.
  2. `INVESTMENT_PURCHASE`: Đầu tư xây dựng, mua sắm từ NSNN, quỹ phát triển HĐSN, quỹ khấu hao, nguồn hợp pháp khác.
  3. `SPONSORSHIP_DONATION_JV`: Viện trợ, tài trợ, vốn vay, vốn huy động, biếu tặng, liên doanh, liên kết.
  4. `SCIENCE_TECH_PROJECT`: Hình thành qua triển khai nhiệm vụ **khoa học, công nghệ và đổi mới sáng tạo** (đề tài NCKH).
- **Nguồn kinh phí cho đề xuất mua sắm / sửa chữa (`BudgetSource` — Điều 11.1.c):** `NSNN`, `Học phí & Phí được sử dụng`, `Nguồn thu hoạt động sự nghiệp`, `Quỹ phát triển sự nghiệp`, `Quỹ khen thưởng`, `Quỹ phúc lợi`, `Quỹ & nguồn hợp pháp khác`.

### 4.3. Mục đích sử dụng & Khai thác *(Điều 19–24)* — Enum `UsagePurpose`
1. `DIRECT_MISSION` *(Điều 19.1)*: Giảng dạy, học tập, thực hành, NCKH, nhiệm vụ Nhà nước giao *(lưu ý: Trường hợp **liên kết đào tạo** theo chức năng, nhiệm vụ được giao vẫn xếp vào nhóm `DIRECT_MISSION`, không xếp nhầm sang kinh doanh thương mại)*.
2. `AUXILIARY_SUPPORT` *(Điều 19.2)*: Hoạt động phụ trợ trực tiếp (ăn uống, tiện ích, giữ xe, KTX, giáo trình, thể chất, vị trí đặt ATM, máy bán hàng tự động, công trình viễn thông, trạm sạc xe, màn hình LED/pano).
3. `COMMERCIAL_LEASE_JV` *(Điều 20–24)*: Khai thác vào mục đích kinh doanh, cho thuê, liên doanh, liên kết *(phải có Đề án được duyệt; bao gồm cả diện tích dôi dư, phòng họp/Lab dùng chung, di tích/phòng truyền thống khi được phép khai thác)*.

### 4.4. Tiêu chuẩn, Định mức *(Điều 5)* & Thuộc tính dữ liệu mở rộng
- **4 nhóm Tiêu chuẩn định mức (`QuotaCategory` — Điều 5.1–2):**
  1. `GENERAL_EQUIPMENT`: Máy móc, thiết bị dùng chung *(theo QĐ 15/2025/QĐ-TTg)*.
  2. `EDU_SPECIALIZED_EQUIPMENT`: Máy móc, thiết bị chuyên dùng thuộc lĩnh vực GD&ĐT *(phòng Lab, thực hành)*.
  3. `VEHICLE`: Định mức sử dụng xe ô tô công.
  4. `NTU_CUSTOM`: Định mức nội bộ do Phòng HT&CNTT xây dựng, trình cấp thẩm quyền duyệt (`DRAFT` → `APPROVED`).
- **Thuộc tính bắt buộc trên `Assets` & `AssetModels`:**
  - *Định danh & Vị trí:* `asset_code`, `qr_code`, `managing_unit_id`, `home_location_id`, `current_location_id`, `assigned_user_id`, `is_shared_facility`.
  - *Tài chính & Khấu hao *(Điều 13.4, 28.1, 33)*:* `original_cost`, `depreciation_rate`, `accumulated_depreciation`, `remaining_value`, `useful_life_months`, `put_in_use_date`, **`is_pending_accounting_valuation`** *(tài sản có hiện vật nhưng chưa hạch toán nguyên giá trên sổ kế toán — Điều 33.1.c)*.
  - *Bảo dưỡng & Rủi ro *(Điều 4.2, 15.2.d)*:* **`maintenance_interval_days`** *(chu kỳ bảo dưỡng khuyến cáo NSX / hạn kiểm định PCCC)*, `next_maintenance_due_date`, `insurance_policy_no`, `insurance_expiry`.
  - *Tuân thủ:* `is_state_secret` *(Điều 8.1)*, `is_under_lease_or_jv` *(Điều 26.4)*, `quota_standard_id` *(Điều 5)*.
- **Các bảng mở rộng chuẩn hóa từ Quy chế:**
  - `AssetRevaluations` *(Điều 33)*: Lịch sử đánh giá lại giá trị tài sản (7 lý do chuẩn Điều 33.1, giá trị cũ/mới, số quyết định).
  - `AssetUsageLogs` *(Điều 15.1.b)*: Nhật ký tần suất/giờ sử dụng thiết bị.
  - `GatePassLogs` *(Điều 14.2)*: Sổ kiểm soát tài sản công mang ra/vào cổng Trường.
  - `AssetDocuments` *(Điều 17.4, 35.1)*: Hồ sơ số hóa đính kèm (hóa đơn, hợp đồng, biên bản, quyết định) + trường **`physical_archive_unit_id`** *(xác định đơn vị đang lưu giữ hồ sơ giấy gốc)*.
  - `ExploitationContracts` *(Điều 20–24)*: Hồ sơ Đề án (checklist 3 tài liệu bắt buộc Điều 22.1; tách Đề án bổ sung nếu thêm tài sản mới Điều 22.2), Hợp đồng cho thuê/liên kết, **`lessee_added_investment_value`** *(giá trị bên thuê đầu tư thêm thuộc về Trường khi hết hạn — Điều 20.2.d, 24.5)*, và **4 khoản chi phí hợp lý** *(khấu hao, định giá/đấu giá, vận hành, khác — Điều 24.6)* để tính doanh thu thuần.
  - `ApproverDelegations` *(Điều 11.2.a)*: Cấu hình ủy quyền ký duyệt của Hiệu trưởng cho Phó Hiệu trưởng.
  - `FeedbackSuggestions` & `RegulationDocuments` *(Điều 8.3.a, 12.9, 15.2.c, 37.5)*: Kho văn bản quy định nội bộ & Hộp thư góp ý/kiến nghị giám sát của VC, NLĐ.

---

## 5. Vòng đời Tài sản (Asset Lifecycle State Machine)

Toàn bộ tài sản hữu hình chuyển đổi qua Enum trạng thái chuẩn (`AssetStatus` — loại bỏ lỗi 3 cờ boolean của Snipe-IT):

```mermaid
stateDiagram-v2
    [*] --> IN_STOCK : Mua sắm / Tiếp nhận tài trợ chưa cấp phát (Điều 17.6)
    IN_STOCK --> IN_USE : Hiệu trưởng giao + HT&CNTT xác nhận bàn giao (Điều 16)
    IN_USE --> IN_USE : Điều chuyển nội bộ (Trưởng ĐV) / Liên đơn vị (HT) / Tái cơ cấu ĐV (Điều 26, 34.1)
    IN_USE --> UNDER_MAINTENANCE : Hư hỏng -> Phiếu 01/BTBDSC -> Sửa chữa (Điều 17.7)
    UNDER_MAINTENANCE --> IN_USE : Hoàn tất sửa chữa / bảo dưỡng (có thể gắn cờ sáng kiến phục hồi - Điều 36.1)
    UNDER_MAINTENANCE --> PENDING_DISPOSAL : Hư hỏng không sửa được / sửa không hiệu quả (Điều 28.1.b)
    IN_USE --> LEASED_OR_JV : Khai thác cho thuê / liên doanh theo Đề án (Điều 21-24)
    LEASED_OR_JV --> IN_USE : Hết hạn hợp đồng khai thác (xét đánh giá lại nếu bên thuê đầu tư thêm - Điều 20.2.d)
    IN_USE --> RECLAIMED : Quyết định thu hồi về Trường (Điều 25)
    RECLAIMED --> IN_USE : Điều chuyển cho đơn vị mới (Điều 25.4.a)
    RECLAIMED --> PENDING_DISPOSAL : Đề xuất Bán / Thanh lý / Tiêu hủy (Điều 25.4.b-c)
    IN_USE --> PENDING_DISPOSAL : Hết hạn sử dụng / Khấu hao hết (Điều 28.1.a)
    IN_USE --> LOST_OR_DAMAGED : Báo mất / Bị hủy hoại (Điều 30)
    PENDING_DISPOSAL --> LIQUIDATED : Hoàn tất Thanh lý / Bán (Điều 27, 28)
    PENDING_DISPOSAL --> DESTROYED : Hoàn tất Tiêu hủy (Điều 29)
    LOST_OR_DAMAGED --> WRITTEN_OFF : Phòng Tài chính ghi giảm sau phê duyệt (Điều 30.1.b)
    LIQUIDATED --> [*]
    DESTROYED --> [*]
    WRITTEN_OFF --> [*]
```

---

## 6. Đặc tả 10 Luồng Nghiệp vụ & 22 Quy tắc cứng (Business Rules)

### 6.1. Chi tiết 10 Luồng Nghiệp vụ cốt lõi

| Mã Luồng | Tên Luồng Nghiệp vụ | Căn cứ | Trình tự các bước chuẩn hóa trên Web |
| :--- | :--- | :--- | :--- |
| **WF-01** | **Kế hoạch Mua sắm / Bảo trì hằng năm** | Điều 11.1.c, 15.1.a, 17.3 | Đơn vị lập đề xuất (chọn `BudgetSource`, tự động check định mức `BR-04`) ➔ Phòng HT&CNTT rà soát, thẩm định ➔ Phòng Tài chính tổng hợp & lập dự toán ➔ Hiệu trưởng phê duyệt *(hoặc duyệt báo cáo Đảng ủy)*. |
| **WF-02** | **Nhập kho & Cấp phát bàn giao** | Điều 16.1–3, 17.6 | Tài sản mới mua/tài trợ/KH&CN nhập kho (`IN_STOCK`) kèm hồ sơ số hóa ➔ Cấp phát cho Đơn vị/VC, NLĐ ➔ Lập Biên bản bàn giao ➔ Phòng HT&CNTT xác nhận trên phần mềm ➔ Cập nhật sổ đơn vị (`IN_USE`). |
| **WF-03** | **Sửa chữa, Bảo trì đột xuất & Định kỳ** | Điều 12.4, 15.2.d, 17.7, 36.1 | Nhắc lịch bảo dưỡng định kỳ theo NSX **hoặc** VC/NLĐ báo hỏng qua Trưởng đơn vị ➔ Tạo **Phiếu đề nghị sửa chữa (`01/BTBDSC`)** ➔ Phòng HT&CNTT kiểm tra hiện trạng ➔ Chuyển `UNDER_MAINTENANCE` ➔ Nghiệm thu, ghi chi phí *(có thể gắn cờ sáng kiến phục hồi thiết bị — Điều 36.1)* ➔ Trả về `IN_USE` *(hoặc gợi ý thanh lý nếu sửa không hiệu quả)*. |
| **WF-04A** | **Điều chuyển NỘI BỘ trong 1 đơn vị** | Điều 15.1.c, 26.3 | Trưởng đơn vị lập phiếu điều chuyển giữa các phòng/cá nhân thuộc đơn vị ➔ Xác nhận giao nhận nội bộ ➔ Cập nhật sổ đơn vị ➔ Hệ thống **tự động gửi thông báo điện tử** đến Phòng HT&CNTT & Phòng Tài chính. |
| **WF-04B** | **Điều chuyển LIÊN ĐƠN VỊ** | Điều 16.2, 26.2–4 | Đơn vị/Phòng HT&CNTT đề xuất ➔ Chặn cứng nếu đang cho thuê/liên kết (`BR-05`) ➔ Hiệu trưởng quyết định ➔ 2 đơn vị bàn giao có xác nhận của Phòng HT&CNTT ➔ Transaction ghi giảm bên giao, ghi tăng bên nhận *(giá trị thanh toán = 0)*. |
| **WF-05** | **Thu hồi tài sản** | Điều 25 | Phòng HT&CNTT + Phòng Tài chính rà soát *(sai đối tượng, vượt định mức, không còn nhu cầu, đổi mới công nghệ, tự nguyện trả)* ➔ Hiệu trưởng quyết định ➔ Bàn giao nguyên trạng *(khóa tháo dỡ — `BR-07`)* ➔ `RECLAIMED` ➔ Xử lý tiếp *(Điều chuyển / Bán / Thanh lý / Tiêu hủy)*. |
| **WF-06** | **Thanh lý / Bán / Tiêu hủy** | Điều 27, 28, 29, 31 | Kiểm tra điều kiện *(hết hạn/khấu hao hết, hỏng không sửa được/sửa không hiệu quả, diện tiêu hủy bí mật/môi trường)* ➔ Phân luồng thẩm quyền `500 triệu` (`BR-06`) ➔ Phê duyệt ➔ Ghi nhận hình thức xử lý + vật tư thu hồi dùng lại *(nếu phá dỡ — `BR-08`)* + quyết toán tiền thu/chi bù xử lý *(Điều 31)*. |
| **WF-07** | **Báo sự cố xuyên đơn vị & Xử lý Mất/Hủy hoại** | Điều 30, 36.2 | - **Nhánh A (Sự cố bất thường):** Bất kỳ VC, NLĐ nào quét QR báo mất/hỏng/bất thường *(kể cả tài sản không thuộc đơn vị mình — Điều 30.3)* kèm ảnh hiện trường ➔ Gửi Phòng HT&CNTT & CC Trưởng đơn vị chủ quản.<br>- **Nhánh B (Xử lý mất/hủy hoại):** Báo Hiệu trưởng, HT&CNTT, Tài chính ➔ *Bất khả kháng:* Tài chính ghi giảm; *Lỗi chủ quan:* theo dõi bồi thường bằng **hiện vật** *(tạo TS mới link `replaces_asset_id`)* hoặc **tiền** *(mua thay thế)* + xử lý trách nhiệm. |
| **WF-08** | **Kiểm kê định kỳ (01/01) & Đột xuất** | Điều 34 | Phòng HT&CNTT tạo Đợt kiểm kê *(định kỳ `0h00 ngày 01/01`, đột xuất, hoặc tái cơ cấu)* ➔ Đơn vị quét QR đối chiếu ➔ HT&CNTT & Tài chính kiểm tra ➔ Phân loại **Khớp / Thừa / Thiếu / Hư hỏng / Không dùng** ➔ Thừa *(Tài chính báo BGH ghi tăng)* & Thiếu *(bồi thường hoặc báo BGH ghi giảm)*. |
| **WF-09** | **Nhật ký sử dụng & Kiểm soát ra/vào cổng** | Điều 14.2, 15.1.b | - **Nhật ký sử dụng:** Đơn vị ghi lượt/giờ sử dụng máy móc, thiết bị Lab (làm đầu vào cho Cảnh báo lãng phí).<br>- **Ra/vào cổng:** Văn phòng Trường quét QR ghi nhận tài sản mang ra ngoài công tác/sửa chữa và lúc nhập lại. |
| **WF-10** | **Tái cơ cấu đơn vị & Đồng bộ dữ liệu cũ** | Điều 7.3, 34.1 | - **Tái cơ cấu (`ORG_RESTRUCTURING`):** Khi chia tách/sáp nhập/giải thể đơn vị, tạo đợt kiểm kê bàn giao + **Chuyển giao hàng loạt (Bulk Handover)** toàn bộ tài sản trong 1 Transaction.<br>- **Đồng bộ dữ liệu cũ:** Import hàng loạt Excel từ phần mềm hiện hành của Trường (kiểm tra lỗi schema, trùng mã, thiếu nguyên giá → gắn cờ `is_pending_accounting_valuation`). |

### 6.2. Danh mục 22 Quy tắc nghiệp vụ cứng (Mandatory Business Rules)
Mọi quy tắc sau được **ép cứng ở tầng Backend/Database**:

- **`BR-01` (Không tài sản ngoài sổ sách — Điều 4.1, 36.3):** Mọi tài sản cấp phát bắt buộc gắn 01 `managing_unit_id` và người chịu trách nhiệm; cấm bản ghi mồ côi.
- **`BR-02` (Nhập kho bắt buộc — Điều 17.6):** Tài sản mua mới/tài trợ chưa có biên bản bàn giao phải khởi tạo ở trạng thái `IN_STOCK`.
- **`BR-03` (Xác nhận trung tâm — Điều 16.2):** Điều chuyển liên đơn vị và bàn giao cấp Trường chỉ đổi chủ sở hữu khi có xác nhận của `INFRA_IT_ADMIN` trong 1 Database Transaction.
- **`BR-04` (Kiểm soát 4 nhóm định mức — Điều 5, 9.2–3):** Tự động đối chiếu số lượng hiện có của đơn vị với `QuotaStandards` *(Dùng chung / Chuyên dùng GD&ĐT / Xe ô tô / Nội bộ NTU)* khi đề xuất mua sắm/cấp phát; cảnh báo nếu vượt định mức.
- **`BR-05` (Cấm điều chuyển tài sản đang khai thác — Điều 26.4):** **Chặn tuyệt đối (HTTP 400/422)** thao tác điều chuyển nếu `is_under_lease_or_jv = true`. Khóa cứng giá trị thanh toán = `0` trên mọi phiếu điều chuyển.
- **`BR-06` (Phân cấp thẩm quyền thanh lý 500 triệu — Điều 28.3):**
  - *Nhà làm việc / Công trình sự nghiệp* có `original_cost >= 500,000,000 VNĐ` ➔ Bắt buộc chuyển trạng thái `PENDING_MOET_APPROVAL` (Trình Bộ trưởng Bộ GD&ĐT).
  - *Xe ô tô, nhà cấp 4, tài sản thiết bị khác* có `original_cost < 500,000,000 VNĐ` ➔ Thẩm quyền duyệt bởi `RECTOR` (Hiệu trưởng).
- **`BR-07` (Cấm tháo dỡ khi thu hồi — Điều 25.2):** Khóa mọi thao tác tách linh kiện/phụ kiện đi kèm khi tài sản đã có Quyết định thu hồi.
- **`BR-08` (Vật tư thu hồi sau phá dỡ — Điều 28.2.a):** Khi thanh lý bằng phá dỡ/hủy bỏ, cho phép sinh bản ghi vật tư thu hồi còn dùng được để điều chuyển/bán/tái sử dụng.
- **`BR-09` (Hủy bỏ 2 loại vật tiêu hao — Điều 18.3):** `is_consumed_on_use = true` dùng hết trừ kho thẳng; cả 2 loại vật tiêu hao còn tồn khi quá `expiry_date` hoặc hết giá trị sử dụng đều bắt buộc lập phiếu **Hủy bỏ** có xác nhận của Phòng HT&CNTT & Phòng Tài chính.
- **`BR-10` (Quy tắc Cho thuê & Gia hạn — Điều 24.3.b, 24.5):**
  - Thời hạn `< 30 ngày/lần` HOẶC tổng giá trị `< 50,000,000 VNĐ/lần` ➔ Cho phép `DIRECT_LEASE` (niêm yết công khai); ngược lại bắt buộc `AUCTION` (đấu giá).
  - Gia hạn hợp đồng lần đầu `< 5 năm`: Backend bắt buộc kiểm tra `extension_duration <= initial_duration`, `extension_price >= initial_price`, và thời hạn gia hạn nằm trong thời hạn Đề án.
- **`BR-11` (Bảo mật tài sản bí mật nhà nước — Điều 8.1):** Mọi API/Trang thuộc Cổng Công khai & Giám sát bắt buộc lọc cứng `WHERE is_state_secret = false`.
- **`BR-12` (Khấu hao bắt buộc khi khai thác — Điều 21.2.c.iii):** Tài sản trạng thái `LEASED_OR_JV` bắt buộc có cấu hình khấu hao hợp lệ.
- **`BR-13` (Ghi tăng/giảm sau kiểm kê — Điều 34.3):** Chênh lệch kiểm kê (`SURPLUS`/`MISSING`) sinh đề xuất chờ Phòng Tài chính + Ban Giám hiệu phê duyệt trước khi ghi tăng/ghi giảm sổ sách.
- **`BR-14` (Audit Trail bất biến — Điều 4.6–7, 35.1):** Mọi biến động trạng thái, vị trí, chủ sở hữu, nguyên giá đều ghi log append-only bất biến (`who`, `when`, `before`, `after`, `document_ref_no`).
- **`BR-15` (Đánh giá lại tài sản — Điều 33):** Cấm sửa trực tiếp `original_cost` sau khi vào sổ; mọi điều chỉnh giá trị *(bao gồm tài sản chưa hạch toán Điều 33.1.c và phần đầu tư thêm sau khi hết hạn cho thuê Điều 20.2.d)* phải đi qua nghiệp vụ Đánh giá lại.
- **`BR-16` (Ủy quyền phê duyệt hợp lệ — Điều 11.2.a):** Phó Hiệu trưởng chỉ duyệt được phiếu thuộc lĩnh vực và trong khoảng thời gian còn hiệu lực của bản ghi `ApproverDelegations`; mọi thao tác duyệt ghi rõ `acted_as_delegate_for = RECTOR`.
- **`BR-17` (Kiểm soát truy cập Tổ kiểm tra theo thời hạn — Điều 11.1.d):** Tài khoản/quyền `AUDITOR` theo đợt tự động thu hồi quyền truy cập sau `valid_to`.
- **`BR-18` (Đề án khai thác & Đề án bổ sung — Điều 22.1–2):** Không cho trình duyệt Đề án khai thác nếu thiếu 03 nhóm hồ sơ đính kèm bắt buộc; Đề án đã phê duyệt bị khóa danh sách tài sản — phát sinh thêm tài sản mới bắt buộc tạo **Đề án bổ sung**.
- **`BR-19` (Báo cáo sự cố xuyên đơn vị — Điều 30.3):** Bất kỳ VC, NLĐ nào quét QR hợp lệ đều được phép gửi báo cáo mất/hư hỏng/bất thường kể cả khi tài sản không thuộc `unit_id` của mình; hệ thống tự động định tuyến về `INFRA_IT_ADMIN` và thông báo cho `UNIT_MANAGER` chủ quản.
- **`BR-20` (Liên kết bồi thường hiện vật — Điều 30.2):** Khi đóng hồ sơ mất/hủy hoại bằng hình thức bồi thường hiện vật, tài sản thay thế được tạo mới phải gắn khóa ngoại `replaces_asset_id` tới tài sản bị mất.
- **`BR-21` (Phân tách Công khai cấp Đơn vị trực thuộc — Điều 10.3.b):** Đơn vị có `is_independent_accounting = true` được xuất & công khai 4 mẫu `01–04/CKTS` lọc tự động theo cây đơn vị của mình.
- **`BR-22` (Truy vết lưu trữ hồ sơ giấy gốc — Điều 35.1):** Mỗi hồ sơ đính kèm tài sản phải ghi rõ `physical_archive_unit_id` (đơn vị đang giữ bản cứng gốc).

---

## 7. Động cơ Cảnh báo & Hỗ trợ Ra quyết định (Smart Regulation Engine)

Biến các điều khoản phòng chống lãng phí và bảo trì trong QĐ 686 thành **4 cảnh báo tự động** trên Dashboard của Ban Giám hiệu & Phòng HT&CNTT:

| Mã Cảnh báo | Tên Cảnh báo thông minh | Căn cứ QĐ 686 | Logic tính toán tự động trên hệ thống | Hành động đề xuất |
| :--- | :--- | :--- | :--- | :--- |
| **`ALERT-01`** | **Cảnh báo Tài sản nhàn rỗi / Lãng phí** | Điều 9.5 + 15.1.b + 26.1.b,d | Tài sản `IN_USE` không có bản ghi `AssetUsageLogs` trong $> N$ ngày cấu hình *(mặc định 90 ngày)* hoặc tỷ lệ khai thác $< 10\%$. | Gợi ý **Điều chuyển từ nơi thừa sang nơi thiếu** (`WF-04B`) hoặc **Thu hồi** (`WF-05`). |
| **`ALERT-02`** | **Cảnh báo Sửa chữa không hiệu quả** | Điều 28.1.b | Tổng chi phí sửa chữa lũy kế (`SUM(maintenance_cost)`) vượt ngưỡng cấu hình *(vd: $> 50\%$ nguyên giá hoặc $> 70\%$ giá trị còn lại)*, hoặc hỏng $\ge 3$ lần/12 tháng. | Gợi ý chuyển luồng xem xét **Thanh lý tài sản** (`WF-06`). |
| **`ALERT-03`** | **Nhắc lịch Bảo dưỡng NSX & Kiểm định PCCC** | Điều 12.1 + 14.1 + 15.2.d | `today >= next_maintenance_due_date - 15 ngày` *(tính từ `maintenance_interval_days`)*. | Gửi thông báo cho VC, NLĐ giữ tài sản, Trưởng đơn vị & Văn phòng Trường *(nhóm PCCC)*. |
| **`ALERT-04`** | **Cảnh báo Hết hạn (Hợp đồng thuê / Bảo hiểm / Tiêu hao / Bản quyền)** | Điều 4.2 + 18.3 + 24.5 | Hợp đồng cho thuê, bảo hiểm tài sản rủi ro cao, bản quyền phần mềm hoặc lô vật tiêu hao còn $\le 30$ ngày hết hạn. | Nhắc gia hạn *(kiểm tra `BR-10`)*, mua bảo hiểm mới, hoặc lập phiếu hủy bỏ vật tiêu hao hết hạn (`BR-09`). |

---

## 8. Hệ thống Biểu mẫu, Sổ sách & Cổng Công khai Tài sản công

### 8.1. Cổng Công khai Tài sản công 2 cấp & Hộp thư Giám sát *(Điều 8, 10, 12.9, 37.5)*
- **2 cấp công khai:** Toàn Trường *(Phòng HT&CNTT xuất bản)* và Từng đơn vị trực thuộc hạch toán độc lập *(Đơn vị xuất bản)* — tự động áp dụng `BR-11` (ẩn tài sản bí mật nhà nước).
- **4 Biểu mẫu công khai hằng năm *(Phụ lục I)*:**
  - **`01/CKTS`:** Công khai việc **hình thành** tài sản công hằng năm *(tổng hợp theo 4 `FundingSource`)*.
  - **`02/CKTS`:** Công khai tình hình **sử dụng** tài sản công hằng năm *(theo Đơn vị, nhóm tài sản, mục đích sử dụng, giá trị còn lại)*.
  - **`03/CKTS`:** Công khai tình hình **xử lý** tài sản công hằng năm *(Thu hồi, Điều chuyển, Bán, Thanh lý, Tiêu hủy, Ghi giảm mất/hủy hoại)*.
  - **`04/CKTS`:** Công khai tình hình **khai thác** tài sản công hằng năm *(Hợp đồng cho thuê/liên kết, doanh thu, 4 khoản chi phí hợp lý, doanh thu thuần)*.
- **Tích hợp trên Cổng Công khai:**
  - **Thư viện Văn bản & Nội quy** *(Điều 8.3.a, 12.9)*: Lưu QĐ 686, tiêu chuẩn định mức, biểu mẫu hướng dẫn.
  - **Hộp thư Kiến nghị Giám sát / Phản ánh vướng mắc** *(Điều 8.3.a, 15.2.c, 37.5)*: VC, NLĐ gửi ý kiến trực tuyến cho Phòng HT&CNTT tổng hợp báo cáo Hiệu trưởng.

### 8.2. Báo cáo Định kỳ & Biểu mẫu Vận hành
- **Báo cáo biến động giá trị & số lượng HẰNG QUÝ (Q1–Q4) và HẰNG NĂM** *(Điều 13.5, 35.2)*.
- **Gói Báo cáo giải trình gửi Ban Giám hiệu & Đảng ủy** *(Trang 2, Điều 11.1.d, 17.3)*.
- **Phiếu đề nghị sửa chữa (`01/BTBDSC`)** *(Điều 17.7)*; **Biên bản bàn giao / Điều chuyển 3 bên** *(Điều 16.2, 26)*; **Biên bản Kiểm kê mốc `0h00 ngày 01/01` / đột xuất / tái cơ cấu** *(Điều 34)*.
- **Sổ theo dõi tài sản tại đơn vị** *(Điều 15.1.b)*, **Nhật ký sử dụng thiết bị** *(Điều 15.1.b)*, và **Sổ kiểm soát tài sản ra/vào Trường** *(Điều 14.2)*.

---

## 9. Quy chuẩn Phạm vi triển khai Web (Scope Control — Option 2)

| Mức độ | Phân hệ / Chức năng | Ghi chú triển khai |
| :--- | :--- | :--- |
| **Mức 1: BẮT BUỘC (Core + Smart Regulation Engine)** | - Auth (`MCB/MGV` + Email, không tự đăng ký) & Trang Admin `/admin/users` (tạo tài khoản, cấp/reset mật khẩu, `must_change_password`, khóa/mở khóa, Bulk Import Users)<br>- RBAC 8 vai trò NTU + Ủy quyền (`ApproverDelegations`) + `AUDITOR` có thời hạn<br>- Cây cơ cấu Đơn vị đa tầng (`is_independent_accounting`) → Tòa nhà → Phòng<br>- Quản lý 4 nhóm tài sản (Hữu hình, Vô hình/Phần mềm, 2 loại Vật tiêu hao, Tài nguyên) + 4 Nguồn hình thành + 4 nhóm Định mức + Nguyên giá/Khấu hao<br>- Đầy đủ vòng đời (`WF-01` → `WF-10`), 22 Business Rules cứng, Bulk Import/Export Excel từ phần mềm cũ & Tái cơ cấu đơn vị<br>- Kiểm kê QR (mốc `01/01`, đột xuất, tái cơ cấu) + Xử lý Thừa/Thiếu<br>- **4 Cảnh báo thông minh** (`ALERT-01` → `ALERT-04`) & Báo cáo sự cố QR xuyên đơn vị<br>- Cổng Công khai 2 cấp (`01–04/CKTS`), Báo cáo Quý/Năm/Đảng ủy, Thư viện Văn bản & Kiến nghị giám sát, Nhật ký sử dụng & Audit Trail bất biến | Xây dựng đầy đủ UML, Backend API, Frontend UI responsive và bộ kiểm thử xác minh. |
| **Mức 2: NHẸ (Quản lý Hồ sơ & Kích hoạt Rule)** | - Quản lý hồ sơ Đề án & Hợp đồng cho thuê/liên kết (`ExploitationContracts` — kích hoạt `BR-05`, `BR-10`, `BR-18` và đổ số liệu `04/CKTS`)<br>- Lịch sử Đánh giá lại tài sản (`AssetRevaluations` — kích hoạt `BR-15`)<br>- Sổ kiểm soát tài sản ra/vào cổng bằng QR (`GatePassLogs`)<br>- Theo dõi Bảo hiểm rủi ro cao & Cờ sáng kiến phục hồi thiết bị (`is_recovery_initiative`) | Thiết kế dạng tab/form gọn nhẹ gắn vào trang tài sản, không phình thành module cồng kềnh. |
| **Mức 3: NGOÀI PHẠM VI (Out of Scope)** | - Sàn đấu giá trực tuyến & quy trình đấu thầu lựa chọn nhà thầu *(Luật Đấu thầu)*<br>- Hạch toán kế toán ngân sách, nộp thuế, phân phối quỹ sự nghiệp chi tiết *(phần mềm kế toán Phòng Tài chính)*<br>- Quy trình góp vốn quyền SHTT thành lập doanh nghiệp KH&CN *(Điều 20.3)* | Nêu minh bạch trong mục *Giới hạn phạm vi* của báo cáo đồ án để chủ động bảo vệ trước Hội đồng. |

---

## 10. Danh sách Tài liệu/Phụ lục cần đối chiếu thêm với Giảng viên

| Hạng mục | Nội dung cần đối chiếu | Trạng thái | Phương án dự phòng nếu chưa có bản gốc |
| :--- | :--- | :---: | :--- |
| **Phụ lục I** | 4 Biểu mẫu công khai: `01/CKTS` → `04/CKTS` *(Điều 10)* | Chưa có trong PDF | Thiết kế chuẩn cột theo Thông tư 120/2025/TT-BTC *(dẫn chiếu Trang 1 QĐ 686)*. |
| **Phụ lục II** | Trình tự, thủ tục bảo trì, bảo dưỡng, sửa chữa *(Điều 12.4)* | Chưa có trong PDF | Áp dụng luồng chuẩn `WF-03` đã chưng cất từ Điều 12.4 & Điều 17. |
| **Phụ lục III** | Trình tự thu hồi *(Điều 25.5)* & Biểu mẫu **`01/BTBDSC`** *(Điều 17.7)* | Chưa có trong PDF | Thiết kế form `01/BTBDSC` chuẩn hành chính (Đơn vị, Mã TS, Hiện trạng, Đề xuất, Xác nhận HT&CNTT). |
| **Phụ lục IV – VIII** | Trình tự điều chuyển, bán, thanh lý, tiêu hủy, xử lý mất/hủy hoại *(Điều 26–30)* | Chưa có trong PDF | Áp dụng các luồng `WF-04` → `WF-07` theo đúng Điều 26–30. |
| **File mẫu phần mềm cũ** | Mẫu Excel xuất từ *"Hệ thống phần mềm quản lý tài sản hiện hành"* *(Điều 7.3)* | Chưa có | Thiết kế Template Excel chuẩn (có trình map cột linh hoạt khi Import). |

*(Lưu ý văn bản gốc: Điều 17.7 dẫn chiếu Biểu mẫu `01/BTBDSC` thuộc Phụ lục III, trong khi Điều 12.4 ghi bảo trì/sửa chữa tại Phụ lục II và Điều 25.5 ghi thu hồi tại Phụ lục III — đối chiếu lại nếu nhận được file phụ lục đầy đủ).*

---

## 11. Ma trận Truy xuất chéo (Traceability: QĐ 686 ⟷ Module Web ⟷ UML)

| Nhóm Điều khoản QĐ 686 | Module Web tương ứng | Sơ đồ UML cần vẽ ở Giai đoạn 1 |
| :--- | :--- | :--- |
| Điều 6, 10.3.b, 11–15 | `Identity, RBAC & Delegation` + `Org Tree` | Use Case Diagram (8 Actor NTU) |
| Điều 4.3, 5, 7, 18, 19, 33, 35.1 | `Asset Catalog`, `Consumables`, `Licenses`, `Quotas`, `Documents` | Domain Class Diagram + Relational ERD |
| Điều 16, 17, 25–31, 36.1 | `Asset Lifecycle`, `Maintenance`, `Transfer`, `Disposal`, `Incident` | State Machine Diagram + Activity & Sequence Diagrams (`WF-01` → `WF-07`) |
| Điều 7.3, 34 | `QR Inventory Audit`, `Org Restructuring`, `Bulk Import/Export` | Activity & Sequence Diagram (`WF-08`, `WF-10`) |
| Điều 9.5, 14.2, 15.1.b, 20–24, 28.1.b | `Smart Regulation Alerts`, `Usage Logs`, `Gate Pass`, `Exploitation Contracts` | Class Diagram + Activity Diagram cảnh báo thông minh |
| Điều 8, 10, 12.9, 13.4–5, 35.2, 37.5 | `2-Tier Public Disclosure Portal`, `Quarterly/Annual Reports`, `Feedback & Docs` | Component & Deployment Diagram + Đặc tả mẫu `01–04/CKTS` |
