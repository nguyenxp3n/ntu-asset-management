# 02. SƠ ĐỒ HÀNH VI HỆ THỐNG (STATE MACHINE, ACTIVITY & SEQUENCE UML)

> **Căn cứ nghiệp vụ:** [`QUY_CHUAN_NGHIEP_VU_QD686.md`](../../QUY_CHUAN_NGHIEP_VU_QD686.md) (QĐ số 686/QĐ-ĐHNT ngày 11/5/2026)  
> **Mục tiêu:** Mô hình hóa chính xác vòng đời trạng thái tài sản và trình tự tương tác giữa các tác nhân – lớp ứng dụng – cơ sở dữ liệu cho các luồng nghiệp vụ trọng tâm.

---

## 1. Sơ đồ Trạng thái Vòng đời Tài sản (State Machine Diagram)

Thay thế cơ chế 3 cờ boolean rời rạc của Snipe-IT bằng **1 Enum `AssetStatus` duy nhất** phản ánh đầy đủ 37 Điều của QĐ 686:

```mermaid
stateDiagram-v2
    [*] --> IN_STOCK : WF-02 Nhập kho (Mua sắm / Tài trợ / KH&CN) [BR-02]

    IN_STOCK --> IN_USE : WF-02 Cấp phát bàn giao (HT&CNTT xác nhận) [BR-03]
    IN_STOCK --> PENDING_DISPOSAL : Hư hỏng trong kho / Quyết định xử lý

    IN_USE --> IN_USE : WF-04A/B Điều chuyển Nội bộ / Liên ĐV / Tái cơ cấu [BR-05]
    IN_USE --> UNDER_MAINTENANCE : WF-03 Phiếu sửa chữa 01/BTBDSC được tiếp nhận
    UNDER_MAINTENANCE --> IN_USE : Hoàn tất bảo trì / sửa chữa
    UNDER_MAINTENANCE --> PENDING_DISPOSAL : Hỏng không sửa được / Sửa không hiệu quả [ALERT-02]

    IN_USE --> LEASED_OR_JV : Hợp đồng cho thuê / liên kết hiệu lực [BR-10, BR-12]
    LEASED_OR_JV --> IN_USE : Hết hạn hợp đồng khai thác

    IN_USE --> RECLAIMED : WF-05 Quyết định thu hồi về Trường [BR-07]
    RECLAIMED --> IN_USE : Điều chuyển cho đơn vị mới
    RECLAIMED --> PENDING_DISPOSAL : Đề xuất Bán / Thanh lý / Tiêu hủy

    IN_USE --> PENDING_DISPOSAL : Hết hạn sử dụng / Khấu hao hết (Điều 28.1.a)
    IN_USE --> LOST_OR_DAMAGED : WF-07 Báo mất / Bị hủy hoại (Điều 30)

    PENDING_DISPOSAL --> LIQUIDATED : WF-06 Hoàn tất Thanh lý / Bán [BR-06, BR-08]
    PENDING_DISPOSAL --> DESTROYED : WF-06 Hoàn tất Tiêu hủy (Điều 29)
    LOST_OR_DAMAGED --> WRITTEN_OFF : Phòng Tài chính ghi giảm sau phê duyệt

    LIQUIDATED --> [*]
    DESTROYED --> [*]
    WRITTEN_OFF --> [*]
```

---

## 2. Sơ đồ Hoạt động (Activity Diagrams)

### 2.1. Activity Diagram: Cấp phát & Điều chuyển Tài sản (`WF-02` & `WF-04A/B`)

```mermaid
flowchart TD
    START(("Bắt đầu")) --> CHOOSE{"Loại giao dịch?"}

    CHOOSE -->|"Cấp phát từ kho (WF-02)"| CHK_STOCK{"Tài sản đang\nIN_STOCK?"}
    CHK_STOCK -->|"Không"| ERR1["Từ chối (HTTP 422)"] --> END1(("Kết thúc"))
    CHK_STOCK -->|"Có"| CHK_QUOTA{"Kiểm tra định mức\nđơn vị đích [BR-04]"}
    CHK_QUOTA -->|"Vượt định mức"| WARN_Q["Cảnh báo & yêu cầu\nghi rõ lý do ngoại lệ"] --> SIGN_HT
    CHK_QUOTA -->|"Đạt định mức"| SIGN_HT["Phòng HT&CNTT xác nhận\nBiên bản bàn giao [BR-03]"]
    SIGN_HT --> TX_ALLOC["DB Transaction:\nĐổi IN_USE + Gắn Đơn vị/Vị trí\n+ Ghi AuditLogs [BR-14]"]
    TX_ALLOC --> PDF_ALLOC["Xuất Biên bản PDF 3 bên\n& Tem mã QR"] --> END1

    CHOOSE -->|"Điều chuyển (WF-04)"| CHK_LEASE{"Tài sản đang cho thuê/\nliên kết? [BR-05]"}
    CHK_LEASE -->|"Có"| ERR2["CHẶN CỨNG HTTP 422\n(Điều 26.4 QĐ 686)"] --> END1
    CHK_LEASE -->|"Không"| SCOPE{"Phạm vi điều chuyển?"}

    SCOPE -->|"Nội bộ 1 đơn vị (WF-04A)"| UNIT_OK["Trưởng đơn vị xác nhận\ngiao nhận nội bộ (Giá = 0)"]
    UNIT_OK --> TX_INT["DB Transaction:\nĐổi phòng/người giữ\n+ Ghi AuditLogs"]
    TX_INT --> NOTIFY_INT["Tự động gửi thông báo đến\nPhòng HT&CNTT & Phòng Tài chính"] --> END1

    SCOPE -->|"Liên đơn vị (WF-04B)"| RECTOR_APP{"Hiệu trưởng / PHT ủy quyền\nphê duyệt? [BR-16]"}
    RECTOR_APP -->|"Từ chối"| END1
    RECTOR_APP -->|"Duyệt"| HT_CONF["Phòng HT&CNTT xác nhận\nbàn giao 2 đơn vị [BR-03]"]
    HT_CONF --> TX_EXT["DB Transaction:\nGhi giảm ĐV cũ + Ghi tăng ĐV mới\n(Giá = 0) + Ghi AuditLogs"] --> END1
```

### 2.2. Activity Diagram: Bảo trì, Sửa chữa (`WF-03` — `01/BTBDSC`) & Thanh lý phân cấp 500 triệu (`WF-06`)

```mermaid
flowchart TD
    S(("Bắt đầu")) --> TRIG{"Nguồn phát sinh?"}
    TRIG -->|"Nhắc lịch định kỳ NSX / PCCC"| FORM_FIX["Tạo Phiếu đề nghị sửa chữa\nBiểu mẫu 01/BTBDSC"]
    TRIG -->|"Báo hỏng đột xuất / QR"| FORM_FIX
    TRIG -->|"Hết khấu hao / Đề xuất thanh lý"| DISP_START["Tạo Hồ sơ Thanh lý / Bán / Tiêu hủy"]

    FORM_FIX --> HT_CHECK["Phòng HT&CNTT kiểm tra hiện trạng"]
    HT_CHECK --> FIXABLE{"Có sửa được &\nhiệu quả không?"}
    FIXABLE -->|"Có"| SET_M["Đổi trạng thái UNDER_MAINTENANCE"]
    SET_M --> DONE_M["Nghiệm thu + Lưu chi phí\n(+ Cờ sáng kiến phục hồi nếu có)"]
    DONE_M --> BACK_USE["Đổi trạng thái IN_USE\n+ Cập nhật ngày bảo dưỡng tiếp"]
    BACK_USE --> CHK_COST{"Tổng chi phí sửa lũy kế\nvượt ngưỡng? [ALERT-02]"}
    CHK_COST -->|"Có"| RAISE_ALERT["Bật cảnh báo: Sửa không hiệu quả\n-> Gợi ý Thanh lý (Điều 28.1.b)"] --> E(("Kết thúc"))
    CHK_COST -->|"Không"| E

    FIXABLE -->|"Không thể sửa"| SET_PD["Đổi trạng thái PENDING_DISPOSAL"] --> DISP_START

    DISP_START --> CHK_500{"Nhà làm việc / Công trình\nnguyên giá >= 500 triệu? [BR-06]"}
    CHK_500 -->|"Có (>= 500tr)"| MOET["Trạng thái PENDING_MOET_APPROVAL\n(Trình Bộ trưởng Bộ GD&ĐT)"]
    CHK_500 -->|"Không (< 500tr)"| RECTOR["Trình Hiệu trưởng phê duyệt\n(Điều 28.3.b)"]

    MOET --> APP_OK{"Được phê duyệt?"}
    RECTOR --> APP_OK
    APP_OK -->|"Không"| E
    APP_OK -->|"Có"| EXEC_DISP["Thực hiện Thanh lý / Bán / Tiêu hủy\n+ Ghi tiền thu hoặc chi bù (Điều 31)"]
    EXEC_DISP --> SALVAGE{"Có vật tư thu hồi\ndùng lại sau phá dỡ? [BR-08]"}
    SALVAGE -->|"Có"| CREATE_MAT["Sinh bản ghi tài sản/vật tư thu hồi\nvào kho (IN_STOCK)"] --> CLOSE_DISP
    SALVAGE -->|"Không"| CLOSE_DISP["DB Transaction:\nĐổi LIQUIDATED / DESTROYED\n+ Ghi AuditLogs"] --> E
```

### 2.3. Activity Diagram: Kiểm kê QR mốc `0h00 ngày 01/01` & Xử lý Thừa/Thiếu (`WF-08`)

```mermaid
flowchart TD
    S(("Bắt đầu")) --> CREATE["Phòng HT&CNTT tạo Đợt kiểm kê\n(01/01 / Đột xuất / Tái cơ cấu)"]
    CREATE --> SNAP["Hệ thống chụp Snapshot\ndanh sách tài sản phạm vi kiểm kê"]
    SNAP --> SCAN["Đơn vị dùng điện thoại mở Web\nquét QR từng thiết bị (html5-qrcode)"]
    SCAN --> MATCH{"So khớp với Snapshot?"}
    MATCH -->|"Đúng mã & Đúng phòng"| M_OK["Đánh dấu MATCHED"]
    MATCH -->|"Đúng mã & Sai phòng"| M_LOC["Đánh dấu WRONG_LOCATION"]
    MATCH -->|"Hư hỏng / Không dùng"| M_BRK["Đánh dấu BROKEN / UNUSED"]
    MATCH -->|"Có hiện vật, không có trong sổ"| M_SUR["Đánh dấu SURPLUS (Tài sản thừa)"]

    M_OK --> MORE{"Còn thiết bị\ncần quét?"}
    M_LOC --> MORE
    M_BRK --> MORE
    M_SUR --> MORE
    MORE -->|"Có"| SCAN
    MORE -->|"Không (Chốt quét)"| MARK_MISS["Tài sản chưa quét trong Snapshot\ntự động thành MISSING (Thiếu)"]

    MARK_MISS --> RECON["Phòng HT&CNTT & Phòng Tài chính\nđối chiếu sổ sách & phân tích nguyên nhân"]
    RECON --> HAS_DIFF{"Có chênh lệch\nThừa / Thiếu?"}
    HAS_DIFF -->|"Không"| EXPORT["Xuất Biên bản Kiểm kê Excel/PDF\n& Đóng đợt kiểm kê"] --> E(("Kết thúc"))
    HAS_DIFF -->|"Có"| PROP["Sinh Đề xuất Ghi tăng (Thừa)\nhoặc Ghi giảm / Bồi thường (Thiếu) [BR-13]"]
    PROP --> BGH{"Ban Giám hiệu\nphê duyệt?"}
    BGH -->|"Duyệt"| APPLY["DB Transaction:\nPhòng Tài chính ghi tăng / ghi giảm\n+ Ghi AuditLogs"] --> EXPORT
    BGH -->|"Yêu cầu rà soát lại"| RECON
```

---

## 3. Sơ đồ Tuần tự (Sequence Diagrams)

### 3.1. Sequence Diagram: Tạo tài khoản từ `/admin/users` & Bắt buộc đổi mật khẩu lần đầu

```mermaid
sequenceDiagram
    actor Admin as INFRA_IT_ADMIN
    actor Staff as Viên chức mới
    participant Web as React SPA
    participant API as Auth & User API (.NET 10)
    participant Svc as UserService
    participant DB as PostgreSQL

    Admin->>Web: Mở /admin/users -> Nhập MCB, Email, Đơn vị, Role, Mật khẩu ban đầu
    Web->>API: POST /api/admin/users (JWT Admin)
    API->>API: Verify Role == INFRA_IT_ADMIN
    API->>Svc: CreateUserAsync(dto)
    Svc->>DB: Check unique employee_code & email
    DB-->>Svc: OK (chưa tồn tại)
    Svc->>Svc: HashPassword(initialPassword) & set must_change_password = true
    Svc->>DB: BEGIN TX -> INSERT users, user_roles, audit_logs -> COMMIT
    DB-->>Svc: Created UserId
    Svc-->>API: 201 Created
    API-->>Web: Trả thông tin tài khoản mới

    Note over Staff,DB: Lần đăng nhập đầu tiên của Viên chức
    Staff->>Web: Nhập MCB + Mật khẩu ban đầu tại /login
    Web->>API: POST /api/auth/login
    API->>DB: Query user by employee_code / email & verify password hash
    DB-->>API: User (is_active=true, must_change_password=true)
    API-->>Web: 200 OK { requirePasswordChange: true, tempToken }
    Web-->>Staff: Chuyển hướng bắt buộc tới màn hình Đổi mật khẩu
    Staff->>Web: Nhập mật khẩu mới
    Web->>API: POST /api/auth/change-password (tempToken)
    API->>DB: UPDATE password_hash, must_change_password = false + audit_logs
    API-->>Web: 200 OK { accessToken, refreshToken }
```

### 3.2. Sequence Diagram: Điều chuyển Liên đơn vị có kiểm tra `BR-05`, `BR-16` & `BR-03`

```mermaid
sequenceDiagram
    actor UnitA as UNIT_MANAGER (ĐV A)
    actor Rector as RECTOR / PHT Ủy quyền
    actor HT as INFRA_IT_ADMIN
    participant API as TransferController
    participant Svc as TransferService
    participant DB as PostgreSQL

    UnitA->>API: POST /api/transfers (assetId, toUnitId=ĐV B, type=INTER_UNIT)
    API->>Svc: CreateTransferRequestAsync()
    Svc->>DB: Load Asset (check status & is_under_lease_or_jv)
    alt is_under_lease_or_jv == true
        Svc-->>API: Throw BusinessRuleException("BR-05: Cấm điều chuyển TS đang cho thuê - Điều 26.4")
        API-->>UnitA: 422 Unprocessable Entity
    else Hợp lệ
        Svc->>DB: INSERT transfer_requests (status=PENDING_APPROVAL, payment_amount=0)
        API-->>UnitA: 201 Created
    end

    Rector->>API: POST /api/transfers/{id}/approve
    API->>Svc: ApproveAsync(currentUser)
    Svc->>DB: Verify Role == RECTOR OR active ApproverDelegation (BR-16)
    Svc->>DB: UPDATE transfer_requests SET status=APPROVED, approved_by, acted_as_delegate_for
    API-->>Rector: 200 OK

    HT->>API: POST /api/transfers/{id}/confirm-handover
    API->>Svc: ConfirmHandoverAsync(id, currentUser)
    Svc->>DB: BEGIN TRANSACTION
    Svc->>DB: UPDATE assets SET managing_unit_id=ĐV B, current_location_id=newLoc
    Svc->>DB: UPDATE transfer_requests SET status=COMPLETED, confirmed_by_ht_id
    Svc->>DB: INSERT audit_logs (action=INTER_UNIT_TRANSFER, before, after, docRef)
    Svc->>DB: INSERT notifications (gửi ĐV A, ĐV B, Phòng Tài chính)
    Svc->>DB: COMMIT TRANSACTION
    API-->>HT: 200 OK (Sẵn sàng xuất Biên bản bàn giao PDF)
```

### 3.3. Sequence Diagram: Quét QR Báo sự cố xuyên đơn vị (`WF-07` — Điều 30.3)

```mermaid
sequenceDiagram
    actor Finder as VC/NLĐ bất kỳ (Mobile)
    participant QR as React Mobile (html5-qrcode)
    participant API as IncidentController
    participant Svc as IncidentService
    participant DB as PostgreSQL

    Finder->>QR: Quét mã QR trên thiết bị bị hỏng/mất bất thường
    QR->>API: GET /api/assets/by-qr/{qrCode}
    API->>DB: Query asset basic info (name, code, unit, location)
    API-->>QR: Trả thông tin thiết bị (kèm nhắc giữ nguyên hiện trường - Điều 30.3)

    Finder->>QR: Chụp ảnh hiện trường + nhập mô tả sự cố + bấm Gửi
    QR->>API: POST /api/incidents (multipart/form-data: assetId, type, description, photos)
    API->>Svc: ReportIncidentAsync(currentUser, dto)
    Note right of Svc: BR-19: Cho phép gửi kể cả khi currentUser.unit_id != asset.managing_unit_id
    Svc->>DB: BEGIN TX -> INSERT incident_reports + attachments + audit_logs
    Svc->>DB: INSERT notifications -> INFRA_IT_ADMIN & CC UNIT_MANAGER(asset.managing_unit_id)
    Svc->>DB: COMMIT TX
    API-->>QR: 201 Created (Mã phiếu sự cố)
```

### 3.4. Sequence Diagram: Quét QR Kiểm kê & Đối chiếu Real-time (`WF-08`)

```mermaid
sequenceDiagram
    actor Checker as Cán bộ Kiểm kê (Mobile)
    participant QR as React Mobile (html5-qrcode)
    participant API as AuditSessionController
    participant Svc as InventoryAuditService
    participant DB as PostgreSQL

    Checker->>QR: Chọn Đợt kiểm kê (VD: Kiểm kê 0h00 01/01/2027) & Phòng hiện tại
    Checker->>QR: Quét mã QR thiết bị
    QR->>API: POST /api/audit-sessions/{sessionId}/scan { qrCode, actualLocationId, condition }
    API->>Svc: RecordScanAsync()
    Svc->>DB: Lookup asset by qrCode & lookup audit_items in sessionId
    alt Có trong Snapshot & Đúng phòng
        Svc->>DB: UPDATE audit_items SET result = MATCHED, scanned_by, scanned_at
    else Có trong Snapshot & Khác phòng
        Svc->>DB: UPDATE audit_items SET result = WRONG_LOCATION, actual_location_id
    else Không thuộc Snapshot (Tài sản ngoài sổ)
        Svc->>DB: INSERT audit_items (result = SURPLUS, note="Tài sản thừa ngoài sổ")
    end
    Svc-->>API: Trả kết quả đối chiếu ngay lập tức (Badge màu + Tiến độ phòng)
    API-->>QR: 200 OK { result, scannedCount, totalCount }
```
