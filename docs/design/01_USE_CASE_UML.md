# 01. PHÂN TÍCH YÊU CẦU & SƠ ĐỒ USE CASE (UML)

> **Căn cứ nghiệp vụ:** [`QUY_CHUAN_NGHIEP_VU_QD686.md`](../../QUY_CHUAN_NGHIEP_VU_QD686.md) (QĐ số 686/QĐ-ĐHNT ngày 11/5/2026)  
> **Phạm vi:** Ứng dụng Web Quản lý Tài sản, Thiết bị Trường Đại học Nha Trang (Cổng nội bộ + Cổng Công khai 2 cấp; không mở tự đăng ký công khai, không mở tài khoản sinh viên).

---

## 1. Danh mục Tác nhân (Actors — 8 Vai trò chuẩn NTU)

| STT | Mã Actor | Tên hiển thị tiếng Việt | Căn cứ QĐ 686 | Mô tả vai trò trong hệ thống |
| :-: | :--- | :--- | :--- | :--- |
| 1 | `INFRA_IT_ADMIN` | **Quản trị HT&CNTT** *(Phòng HT&CNTT)* | Điều 6.1.b, 12 | Chủ trì vận hành phần mềm, quản trị tài khoản (`/admin/users`), danh mục, định mức, xác nhận bàn giao/điều chuyển, đầu mối kiểm kê & công khai cấp Trường. |
| 2 | `RECTOR` | **Ban Giám hiệu** *(Hiệu trưởng / Phó Hiệu trưởng)* | Điều 6.1.a, 11 | Phê duyệt kế hoạch mua sắm/bảo trì, điều chuyển liên đơn vị, thu hồi, thanh lý `< 500 triệu`, Đề án khai thác, ghi tăng/giảm kiểm kê; cấu hình ủy quyền PHT; xuất báo cáo Đảng ủy. |
| 3 | `FINANCE_STAFF` | **Kế toán Tài sản** *(Phòng Tài chính)* | Điều 6.1.b, 13 | Quản lý nguyên giá, tính khấu hao, đánh giá lại tài sản, lập dự toán, chốt báo cáo biến động Quý/Năm, ghi tăng/giảm sau kiểm kê & báo mất. |
| 4 | `UNIT_MANAGER` | **Trưởng đơn vị** *(Khoa, Phòng, Viện, TT, Trường CN)* | Điều 6.2, 15.1 | Quản lý tài sản phạm vi đơn vị, phân công cá nhân/phòng, cập nhật nhật ký sử dụng, **tự duyệt điều chuyển nội bộ**, gửi đề xuất mua sắm/sửa chữa (`01/BTBDSC`)/thanh lý; tự công khai nếu là đơn vị trực thuộc hạch toán độc lập. |
| 5 | `STAFF` | **Viên chức, Người lao động** *(VC, NLĐ)* | Điều 6.2, 8, 15.2 | Xem tài sản được giao, bảo dưỡng định kỳ theo nhắc lịch, báo hỏng nội bộ, **quét QR báo sự cố xuyên đơn vị** *(Điều 30.3)*, xem Cổng Công khai & gửi kiến nghị giám sát. |
| 6 | `LAB_COORD` | **Điều phối Lab** *(TT NC&PTCNC)* | Điều 6.1.b, 12.7 | Phối hợp quy hoạch, giám sát khai thác và tần suất sử dụng hệ thống phòng thí nghiệm, thực hành và thiết bị NCKH liên khoa. |
| 7 | `GATE_SECURITY` | **Kiểm soát Cổng** *(Văn phòng Trường)* | Điều 14 | Quét QR ghi nhận sổ tài sản công mang ra/vào Trường; theo dõi lịch kiểm định thiết bị PCCC & An ninh. |
| 8 | `AUDITOR` | **Thanh tra / Kiểm tra nội bộ** *(Ban TTND & Tổ kiểm tra)* | Điều 8.3.c, 11.1.d | Quyền **chỉ đọc (`Read-only`)** theo thời hạn đợt kiểm tra (`valid_from` → `valid_to`) để rà soát sổ sách, Audit Trail và ghi nhận kiến nghị kiểm tra. |

---

## 2. Sơ đồ Use Case Tổng quát (System-Level Overview)

```mermaid
flowchart LR
    %% Actors
    A_ADMIN["Quản trị HT&CNTT\n(INFRA_IT_ADMIN)"]
    A_RECTOR["Ban Giám hiệu\n(RECTOR)"]
    A_FIN["Phòng Tài chính\n(FINANCE_STAFF)"]
    A_UNIT["Trưởng đơn vị\n(UNIT_MANAGER)"]
    A_STAFF["Viên chức, NLĐ\n(STAFF)"]
    A_LAB["TT NC&PTCNC\n(LAB_COORD)"]
    A_GATE["Văn phòng Trường\n(GATE_SECURITY)"]
    A_AUDIT["Thanh tra / Kiểm tra\n(AUDITOR)"]

    subgraph SYS["HỆ THỐNG WEB QUẢN LÝ TÀI SẢN CÔNG — ĐH NHA TRANG"]
        UC_P1("PKG-01: Xác thực, Tài khoản\n& Quản trị Hệ thống (/admin/users)")
        UC_P2("PKG-02: Danh mục, Cây Đơn vị,\nĐịnh mức & Đồng bộ Dữ liệu")
        UC_P3("PKG-03: Vòng đời Tài sản\n(Nhập kho, Cấp phát, Điều chuyển, Thu hồi)")
        UC_P4("PKG-04: Bảo trì, Sửa chữa (01/BTBDSC),\nSự cố QR & Thanh lý/Tiêu hủy")
        UC_P5("PKG-05: Kiểm kê QR (01/01),\nTái cơ cấu Đơn vị & Khấu hao")
        UC_P6("PKG-06: Nhật ký Sử dụng, Ra/Vào cổng\n& Hồ sơ Khai thác/Cho thuê")
        UC_P7("PKG-07: Cổng Công khai (01-04/CKTS),\nDashboard, Cảnh báo & Giám sát")
    end

    A_ADMIN --> UC_P1
    A_ADMIN --> UC_P2
    A_ADMIN --> UC_P3
    A_ADMIN --> UC_P4
    A_ADMIN --> UC_P5
    A_ADMIN --> UC_P6
    A_ADMIN --> UC_P7

    A_RECTOR --> UC_P1
    A_RECTOR --> UC_P3
    A_RECTOR --> UC_P4
    A_RECTOR --> UC_P5
    A_RECTOR --> UC_P6
    A_RECTOR --> UC_P7

    A_FIN --> UC_P2
    A_FIN --> UC_P3
    A_FIN --> UC_P4
    A_FIN --> UC_P5
    A_FIN --> UC_P6
    A_FIN --> UC_P7

    A_UNIT --> UC_P3
    A_UNIT --> UC_P4
    A_UNIT --> UC_P5
    A_UNIT --> UC_P6
    A_UNIT --> UC_P7

    A_STAFF --> UC_P4
    A_STAFF --> UC_P6
    A_STAFF --> UC_P7

    A_LAB --> UC_P6
    A_LAB --> UC_P7

    A_GATE --> UC_P4
    A_GATE --> UC_P6

    A_AUDIT --> UC_P5
    A_AUDIT --> UC_P7
```

---

## 3. Sơ đồ Use Case Phân rã theo 4 Nhóm Chức năng Trọng tâm

### 3.1. Phân rã PKG-01 & PKG-02: Quản trị Tài khoản (`/admin/users`), Phân quyền & Danh mục

```mermaid
flowchart LR
    ADMIN["INFRA_IT_ADMIN"]
    RECTOR["RECTOR"]
    ALL["Mọi người dùng nội bộ"]

    subgraph AUTH_ADMIN["Phân hệ Xác thực & Quản trị (/admin/*)"]
        UC01("UC-01: Đăng nhập MCB/MGV hoặc Email")
        UC02("UC-02: Đổi mật khẩu bắt buộc lần đầu")
        UC03("UC-03: Tạo tài khoản & cấp mật khẩu (/admin/users)")
        UC04("UC-04: Nhập hàng loạt tài khoản từ Excel")
        UC05("UC-05: Reset mật khẩu & Khóa/Mở khóa tài khoản")
        UC06("UC-06: Cấp quyền AUDITOR có thời hạn")
        UC07("UC-07: Cấu hình Ủy quyền Hiệu trưởng -> PHT")
        UC08("UC-08: Quản trị Cây Đơn vị, Tòa nhà, Phòng")
        UC09("UC-09: Quản trị 4 nhóm Định mức & Danh mục TS")
        UC10("UC-10: Bulk Import tài sản từ phần mềm cũ")
    end

    ALL --> UC01
    UC01 -. "<<include>>" .-> UC02
    ADMIN --> UC03
    ADMIN --> UC04
    ADMIN --> UC05
    ADMIN --> UC06
    ADMIN --> UC07
    RECTOR --> UC07
    ADMIN --> UC08
    ADMIN --> UC09
    ADMIN --> UC10
```

### 3.2. Phân rã PKG-03 & PKG-04: Vòng đời Tài sản, Sửa chữa, Điều chuyển & Xử lý (Thanh lý/Mất)

```mermaid
flowchart LR
    RECTOR["RECTOR"]
    ADMIN["INFRA_IT_ADMIN"]
    FIN["FINANCE_STAFF"]
    UNIT["UNIT_MANAGER"]
    STAFF["STAFF"]

    subgraph LIFECYCLE["Phân hệ Vòng đời & Xử lý Tài sản (WF-01 -> WF-07)"]
        UC11("UC-11: Lập & duyệt Kế hoạch mua sắm/bảo trì năm")
        UC12("UC-12: Nhập kho tài sản mới / tài trợ / KH&CN")
        UC13("UC-13: Cấp phát bàn giao & sinh mã QR")
        UC14("UC-14: Điều chuyển nội bộ trong 1 đơn vị")
        UC15("UC-15: Điều chuyển liên đơn vị (chặn đang cho thuê)")
        UC16("UC-16: Lập & xử lý Phiếu sửa chữa (01/BTBDSC)")
        UC17("UC-17: Quét QR báo sự cố bất thường xuyên đơn vị")
        UC18("UC-18: Thu hồi tài sản về Trường (khóa tháo dỡ)")
        UC19("UC-19: Thanh lý / Bán / Tiêu hủy (phân cấp 500tr)")
        UC20("UC-20: Xử lý Mất/Hủy hoại & Bồi thường hiện vật/tiền")
        UC21("UC-21: Quản lý Vật tiêu hao & Hủy bỏ quá hạn")
    end

    UNIT --> UC11
    ADMIN --> UC11
    FIN --> UC11
    RECTOR --> UC11

    ADMIN --> UC12
    ADMIN --> UC13
    UNIT --> UC13

    UNIT --> UC14
    ADMIN --> UC15
    RECTOR --> UC15
    UNIT --> UC15

    STAFF --> UC16
    UNIT --> UC16
    ADMIN --> UC16

    STAFF --> UC17
    ADMIN --> UC17

    ADMIN --> UC18
    FIN --> UC18
    RECTOR --> UC18

    UNIT --> UC19
    ADMIN --> UC19
    FIN --> UC19
    RECTOR --> UC19

    UNIT --> UC20
    ADMIN --> UC20
    FIN --> UC20
    RECTOR --> UC20

    ADMIN --> UC21
    FIN --> UC21
    UNIT --> UC21
```

### 3.3. Phân rã PKG-05, PKG-06 & PKG-07: Kiểm kê QR, Tài chính, Khai thác & Công khai minh bạch

```mermaid
flowchart LR
    RECTOR["RECTOR"]
    ADMIN["INFRA_IT_ADMIN"]
    FIN["FINANCE_STAFF"]
    UNIT["UNIT_MANAGER"]
    STAFF["STAFF"]
    GATE["GATE_SECURITY"]
    AUDIT["AUDITOR"]

    subgraph OPS_TRANSPARENCY["Kiểm kê QR, Khai thác, Công khai & Cảnh báo"]
        UC22("UC-22: Tổ chức & Quét QR Kiểm kê (01/01 / Đột xuất)")
        UC23("UC-23: Duyệt Ghi tăng (Thừa) / Ghi giảm (Thiếu)")
        UC24("UC-24: Kiểm kê & Chuyển giao hàng loạt khi Tái cơ cấu ĐV")
        UC25("UC-25: Tính khấu hao & Đánh giá lại giá trị tài sản")
        UC26("UC-26: Ghi Nhật ký sử dụng thiết bị & Kiểm soát Ra/Vào cổng")
        UC27("UC-27: Quản lý Hồ sơ Đề án & Hợp đồng Cho thuê/Liên kết")
        UC28("UC-28: Xem & Xuất 4 mẫu Công khai 2 cấp (01-04/CKTS)")
        UC29("UC-29: Xem Dashboard, 4 Cảnh báo thông minh & Báo cáo Quý/Đảng ủy")
        UC30("UC-30: Tra cứu Văn bản quy chế & Gửi Kiến nghị giám sát")
        UC31("UC-31: Kiểm tra Audit Trail & Ghi nhận Kiến nghị kiểm tra nội bộ")
    end

    ADMIN --> UC22
    FIN --> UC22
    UNIT --> UC22

    FIN --> UC23
    RECTOR --> UC23

    ADMIN --> UC24
    RECTOR --> UC24

    FIN --> UC25
    RECTOR --> UC25

    UNIT --> UC26
    GATE --> UC26

    ADMIN --> UC27
    RECTOR --> UC27

    ADMIN --> UC28
    UNIT --> UC28
    STAFF --> UC28

    RECTOR --> UC29
    ADMIN --> UC29
    FIN --> UC29

    STAFF --> UC30
    ADMIN --> UC30

    AUDIT --> UC31
```

---

## 4. Đặc tả chi tiết 10 Use Case Cốt lõi (Use Case Specifications)

### UC-03: Tạo tài khoản & Cấp mật khẩu (`/admin/users`)
- **Tác nhân chính:** `INFRA_IT_ADMIN` (Phòng HT&CNTT)
- **Tiền điều kiện:** Đã đăng nhập quyền `INFRA_IT_ADMIN`. Hệ thống không mở chức năng đăng ký công khai.
- **Luồng chính:**
  1. Admin mở trang `/admin/users` ➔ chọn **Tạo tài khoản mới**.
  2. Nhập `employee_code` (MCB/MGV duy nhất), `full_name`, `email` (`@ntu.edu.vn`), chọn `unit_id` (Đơn vị), chọn 1 hoặc nhiều `Role`, nhập mật khẩu ban đầu *(hoặc bấm tự sinh)*, tích chọn `must_change_password = true`.
  3. Nếu gán `AUDITOR` cho Tổ kiểm tra nội bộ, nhập thêm `valid_from` và `valid_to` (`BR-17`).
  4. Hệ thống validate duy nhất `employee_code`/`email`, băm mật khẩu bằng `PasswordHasher`, lưu bản ghi `Users` + `UserRoles` và ghi Audit Log (`BR-14`).
- **Luồng ngoại lệ:** Trùng MCB/MGV hoặc Email ➔ trả `409 Conflict`. User không thuộc quyền `INFRA_IT_ADMIN` gọi API ➔ chặn `403 Forbidden`.

### UC-13: Cấp phát bàn giao từ kho & Sinh mã QR (`WF-02`)
- **Tác nhân chính:** `INFRA_IT_ADMIN`; **Tác nhân phối hợp:** `UNIT_MANAGER`
- **Tiền điều kiện:** Tài sản đang ở trạng thái `IN_STOCK` (`BR-02`), đã có `asset_code` và `qr_code`.
- **Luồng chính:**
  1. Chọn tài sản từ kho, chọn `managing_unit_id`, `home_location_id`, `assigned_user_id` (`BR-01`).
  2. Hệ thống đối chiếu `QuotaStandards` của đơn vị đích; nếu vượt định mức thì hiển thị cảnh báo bắt buộc ghi lý do (`BR-04`).
  3. Sinh Phiếu bàn giao; khi Phòng HT&CNTT bấm **Xác nhận bàn giao** (`BR-03`), hệ thống chạy DB Transaction: đổi trạng thái `IN_STOCK` ➔ `IN_USE`, cập nhật đơn vị/vị trí/người giữ, ghi `AuditLogs` bất biến (`BR-14`).
  4. Xuất Biên bản bàn giao PDF 3 bên (`QuestPDF`) và nhãn tem QR để dán thiết bị.

### UC-14 & UC-15: Điều chuyển Nội bộ & Điều chuyển Liên đơn vị (`WF-04A/B`)
- **Tác nhân chính:** `UNIT_MANAGER` (nội bộ), `INFRA_IT_ADMIN` + `RECTOR` (liên đơn vị)
- **Tiền điều kiện:** Tài sản ở trạng thái `IN_USE` hoặc `RECLAIMED`.
- **Luồng chính (Nội bộ — `WF-04A`):**
  1. `UNIT_MANAGER` chọn tài sản thuộc đơn vị mình, chọn phòng/cá nhân nhận mới trong cùng cây đơn vị.
  2. Hệ thống kiểm tra `is_under_lease_or_jv == false` (`BR-05`), cập nhật `current_location_id`/`assigned_user_id`, khóa giá trị thanh toán = `0`.
  3. Hệ thống tự động gửi thông báo điện tử đến `INFRA_IT_ADMIN` và `FINANCE_STAFF` *(Điều 26.3)*.
- **Luồng chính (Liên đơn vị — `WF-04B`):**
  1. Tạo yêu cầu điều chuyển từ Đơn vị A sang Đơn vị B ➔ kiểm tra `BR-05`.
  2. `RECTOR` *(hoặc PHT được ủy quyền hợp lệ theo `BR-16`)* phê duyệt quyết định điều chuyển.
  3. `INFRA_IT_ADMIN` xác nhận bàn giao thực tế (`BR-03`) ➔ Transaction ghi giảm sổ Đơn vị A, ghi tăng sổ Đơn vị B, ghi `AuditLogs`.
- **Luồng ngoại lệ:** Tài sản đang cho thuê/liên kết (`is_under_lease_or_jv = true`) ➔ chặn tuyệt đối HTTP `422 Unprocessable Entity` kèm viện dẫn **Điều 26.4 QĐ 686**.

### UC-16: Lập & Xử lý Phiếu sửa chữa `01/BTBDSC` (`WF-03`)
- **Tác nhân chính:** `UNIT_MANAGER` / `STAFF`, `INFRA_IT_ADMIN`
- **Luồng chính:**
  1. VC, NLĐ hoặc Trưởng đơn vị tạo **Phiếu đề nghị sửa chữa (`01/BTBDSC`)** kèm mô tả và ảnh hư hỏng.
  2. Phòng HT&CNTT kiểm tra hiện trạng, xác nhận tiếp nhận ➔ chuyển tài sản sang `UNDER_MAINTENANCE`.
  3. Khi hoàn tất, nhập chi phí sửa chữa, ngày hoàn thành, đánh dấu `is_recovery_initiative` nếu là sáng kiến phục hồi nội bộ *(Điều 36.1)* ➔ trả về `IN_USE` và cập nhật lại `next_maintenance_due_date`.
  4. Hệ thống tự động tính tổng chi phí sửa chữa lũy kế (`ALERT-02`): nếu vượt ngưỡng sửa không hiệu quả thì hiển thị cảnh báo gợi ý lập hồ sơ Thanh lý *(Điều 28.1.b)*.
- **Luồng thay thế:** Kiểm tra không thể sửa chữa ➔ chuyển trạng thái tài sản sang `PENDING_DISPOSAL`.

### UC-17: Quét QR Báo sự cố bất thường xuyên đơn vị (`WF-07`, Điều 30.3)
- **Tác nhân chính:** Bất kỳ `STAFF` nào đã đăng nhập
- **Luồng chính:**
  1. Mở giao diện Mobile Web, quét mã QR trên thiết bị phát hiện hỏng/mất/bất thường *(kể cả thiết bị không thuộc đơn vị mình quản lý — `BR-19`)*.
  2. Hệ thống hiển thị thông tin cơ bản thiết bị, nhắc giữ nguyên hiện trường *(Điều 30.3)*.
  3. Người dùng chụp ảnh hiện trường, nhập mô tả sự cố và gửi báo cáo.
  4. Hệ thống tạo `IncidentReport`, định tuyến thẳng về `INFRA_IT_ADMIN` và tự động gửi thông báo CC cho `UNIT_MANAGER` đang quản lý tài sản đó.

### UC-19: Thanh lý / Bán / Tiêu hủy phân cấp 500 triệu (`WF-06`)
- **Tác nhân chính:** `UNIT_MANAGER`, `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `RECTOR`
- **Luồng chính:**
  1. Đề xuất xử lý tài sản *(hết khấu hao/hư hỏng không sửa được/diện tiêu hủy)*, chọn hình thức: `Thanh lý phá dỡ`, `Bán`, hoặc `Tiêu hủy` *(Hóa chất/Cơ học/Đốt-chôn)*.
  2. Hệ thống tự kiểm tra `BR-06`:
     - Nếu là *Nhà làm việc / Công trình sự nghiệp* có `original_cost >= 500,000,000 VNĐ` ➔ chuyển `PENDING_MOET_APPROVAL` (chờ quyết định Bộ GD&ĐT).
     - Ngược lại (`< 500,000,000 VNĐ`) ➔ trình `RECTOR` duyệt trực tiếp.
  3. Sau phê duyệt và thực thi, ghi nhận tiền thu xử lý, chi phí xử lý (hoặc chi bù theo Điều 31.2), tùy chọn sinh bản ghi **vật tư thu hồi dùng lại** nếu là phá dỡ (`BR-08`), đổi trạng thái sang `LIQUIDATED` hoặc `DESTROYED` và ghi `AuditLogs`.

### UC-22 & UC-23: Kiểm kê QR mốc `01/01` & Xử lý Thừa/Thiếu (`WF-08`)
- **Tác nhân chính:** `INFRA_IT_ADMIN`, `FINANCE_STAFF`, `UNIT_MANAGER`, `RECTOR`
- **Luồng chính:**
  1. `INFRA_IT_ADMIN` tạo Đợt kiểm kê (`ANNUAL_JAN01` mốc `0h00 ngày 01/01`, `ADHOC` đột xuất, hoặc `ORG_RESTRUCTURING` tái cơ cấu), hệ thống đóng băng danh sách snapshot tài sản thuộc phạm vi kiểm kê.
  2. Cán bộ kiểm kê dùng điện thoại mở web quét QR (`html5-qrcode`) từng thiết bị tại phòng ➔ hệ thống tự đánh dấu `MATCHED`, `WRONG_LOCATION`, `BROKEN`; các tài sản không được quét cuối đợt thành `MISSING`; thiết bị quét thấy ngoài sổ thành `SURPLUS`.
  3. Kết thúc quét, Phòng HT&CNTT & Phòng Tài chính rà soát đối chiếu. Với tài sản `SURPLUS`/`MISSING`, hệ thống **không tự động sửa sổ ngay** mà sinh Đề xuất điều chỉnh (`BR-13`) chờ `FINANCE_STAFF` & `RECTOR` duyệt mới ghi tăng/ghi giảm sổ sách và xuất Biên bản kiểm kê Excel/PDF.

### UC-25: Tính khấu hao & Đánh giá lại tài sản (`BR-15`)
- **Tác nhân chính:** `FINANCE_STAFF`, `RECTOR`
- **Luồng chính:**
  1. Định kỳ cuối quý/năm, `FINANCE_STAFF` chạy tác vụ tính khấu hao tự động cho các tài sản hữu hình/vô hình đủ điều kiện (bỏ qua nhóm `is_physical_inventory_only = true` và `is_pending_accounting_valuation = true`).
  2. Khi phát sinh 1 trong 7 lý do tại Điều 33 (nâng cấp, kiểm kê đánh giá lại, tài sản chưa hạch toán kế toán, phần bên thuê đầu tư thêm sau khi hết hợp đồng...), tạo phiếu **Đánh giá lại tài sản** (`AssetRevaluations`) kèm số quyết định. Sau khi duyệt, cập nhật `original_cost`/`remaining_value` trong Transaction và ghi `AuditLogs` (cấm sửa trực tiếp cột nguyên giá).

### UC-27: Quản lý Hồ sơ Đề án & Hợp đồng Cho thuê/Liên kết (`BR-05`, `BR-10`, `BR-18`)
- **Tác nhân chính:** `INFRA_IT_ADMIN`, `RECTOR`
- **Luồng chính:**
  1. Lập Đề án khai thác, bắt buộc đính kèm đủ **3 hồ sơ pháp lý** (`BR-18` — Điều 22.1) và đảm bảo tài sản có cấu hình khấu hao hợp lệ (`BR-12`).
  2. Khi nhập Hợp đồng cho thuê, hệ thống kiểm tra `BR-10`: nếu `< 30 ngày` hoặc `< 50 triệu` cho phép `DIRECT_LEASE`, ngược lại yêu cầu `AUCTION`.
  3. Khi hợp đồng hiệu lực, hệ thống tự bật `is_under_lease_or_jv = true` (kích hoạt khóa điều chuyển `BR-05`) và đổi trạng thái tài sản sang `LEASED_OR_JV`.
  4. Khi gia hạn hợp đồng `< 5 năm`, kiểm tra cứng `extension_duration <= initial_duration` và `extension_price >= initial_price`. Khi tất toán có `lessee_added_investment_value > 0`, gợi ý tạo phiếu Đánh giá lại tăng nguyên giá *(Điều 20.2.d)*.

### UC-28: Công khai tài sản công 2 cấp (`01–04/CKTS`, `BR-11`, `BR-21`)
- **Tác nhân chính:** `INFRA_IT_ADMIN`, `UNIT_MANAGER` *(đơn vị hạch toán độc lập)*, `STAFF`
- **Luồng chính:**
  1. Người quản trị chọn Kỳ công khai (Năm) và Phạm vi (Toàn Trường hoặc Đơn vị trực thuộc `is_independent_accounting = true`).
  2. Hệ thống tự động truy vấn tổng hợp 4 bảng `01/CKTS`, `02/CKTS`, `03/CKTS`, `04/CKTS` với điều kiện lọc cứng **`WHERE is_state_secret = false`** (`BR-11`).
  3. Xuất bản lên route `/cong-khai` và xuất file Excel (`ClosedXML`) / PDF (`QuestPDF`) chuẩn niêm yết. VC, NLĐ có thể xem trực tuyến và gửi kiến nghị giám sát ngay tại cổng này.
