# Phân tích Chuyên sâu Mã nguồn Lõi & Lỗi Thiết kế của Snipe-IT

> **Nguồn phân tích thực tế:** `d:\quản lý tài sẳn NTU\snipe-it` (`grokability/snipe-it`, License: `AGPL-3.0-or-later`, PHP `^8.2`, Laravel `^12.0`).  
> **Mục đích:** Rút trích toàn bộ tinh hoa thiết kế cốt lõi và chỉ rõ các nợ kỹ thuật / lỗi thiết kế thực tế của Snipe-IT để xây dựng lại hệ thống mới vượt trội bằng `ASP.NET Core + React TS + PostgreSQL` cho Trường ĐH Nha Trang (không sao chép mã nguồn gốc).

---

## 1. Tổng quan Thống kê Mã nguồn Thực tế

| Thành phần | Đường dẫn | Số lượng thực tế | Ghi chú kiến trúc |
| :--- | :--- | :---: | :--- |
| **Migrations** | `database/migrations/` | **520 files** | Tạo **61 bảng**, nhưng chỉ có **8 định nghĩa Foreign Key** |
| **Models** | `app/Models/` | **166 files** | ~49 Model thực thể cấp cao + 14 Traits + ~100 file cấu hình Label/Tape |
| **Policies** | `app/Policies/` | **24 files** | Kế thừa từ `SnipePermissionsPolicy` & `CheckoutablePermissionsPolicy` |
| **Controllers** | `app/Http/Controllers/` | **119 files** | **83 Web Controllers** (Blade) + **36 API Controllers** (JSON) |
| **Transformers** | `app/Http/Transformers/` | **39 files** | Chuyển đổi dữ liệu trả về cho tầng API |
| **Services** | `app/Services/` | **5 files** | `AssetCheckoutService`, `PredefinedKitCheckoutService`, `CustomLabelImportValidator`, `Saml`, `SnipeTranslator` |
| **Routes** | `routes/` | **15 files** | `api.php`, `web.php` và các file tách theo entity trong `routes/web/` |

---

## 2. Phân tích `database/migrations/` — Thiết kế Cơ sở Dữ liệu Cốt lõi

### 2.1. Phân nhóm 61 bảng hiện có
1. **Tài sản lõi (Core Assets):** `assets`, `models`, `categories`, `status_labels`, `manufacturers`, `suppliers`, `depreciations`, `asset_uploads`, `asset_external_sources`.
2. **Tổ chức & Vị trí:** `companies`, `departments`, `locations`, `company_user`.
3. **Người dùng & Phân quyền:** `users`, `permission_groups`, `users_groups`, `oauth_*` (6 bảng Passport), `password_resets`, `login_attempts`, `throttle`, `saml_nonces`.
4. **Bàn giao, Yêu cầu & Lịch sử:** `action_logs`, `asset_logs` (cũ), `history`, `checkout_requests`, `checkout_acceptances`, `requested_assets`, `requests`.
5. **Bảo trì & Lịch:** `asset_maintenances` (bảng thực tế trong model `Maintenance` là `maintenances`), `maintenance_types`, `calendar_events`.
6. **Kho phụ trợ & License (ITAM mở rộng):** `accessories`, `accessories_users`, `consumables`, `consumables_users`, `components`, `components_assets`, `licenses`, `license_seats`, `kits`, `kits_accessories`, `kits_consumables`, `kits_licenses`, `kits_models`, `orders`, `order_items`.
7. **Mở rộng & Hệ thống:** `custom_fields`, `custom_fieldsets`, `custom_field_custom_fieldset`, `models_custom_fields`, `settings`, `imports`, `report_templates`, `saved_searches`, `custom_user_labels`, `sync_adapter_instances`.

### 2.2. Các bảng có tần suất chỉnh sửa (Alter Migration) cao nhất
* `settings`: **229 alters** (phình thành bảng hơn 160 cột)
* `users`: **81 alters**
* `assets`: **76 alters**
* `action_logs`: **39 alters**
* `licenses`: **38 alters** | `models`: **36 alters** | `consumables`: **33 alters** | `locations`: **32 alters**

### 2.3. Thiết kế nổi bật đáng học hỏi ở tầng dữ liệu
* **Tách rõ vị trí gốc và vị trí hiện tại trên `assets`:**
  * `rtd_location_id` (*Ready-To-Deploy / Home Location*): Kho hoặc phòng quản lý gốc của tài sản.
  * `location_id`: Vị trí vật lý hiện tại (thay đổi khi cấp phát cho người dùng/phòng khác, và tự reset về `rtd_location_id` khi thu hồi).
* **Gán đa hình (Polymorphic Assignment) trên `assets`:**
  * Dùng cặp cột `assigned_to` + `assigned_type` cho phép 1 tài sản có thể bàn giao cho **3 loại đối tượng**: `User` (Cán bộ/GV), `Location` (Phòng học/Lab), hoặc `Asset` (Thiết bị cha, ví dụ gắn ổ cứng/màn hình vào bộ PC).
* **Nhật ký tập trung đa hình (`action_logs`):**
  * Dùng cặp `item_type` + `item_id` (đối tượng chịu tác động) và `target_type` + `target_id` (đối tượng nhận bàn giao), kèm `action_type`, `note`, `filename`, `log_meta` (JSON diff), `remote_ip`, `user_agent`, `accept_signature`, `action_date`.
* **Tách riêng `models` (AssetModel) và `assets`:**
  * Thông tin dùng chung (tên dòng máy, hãng sản xuất, loại tài sản, khấu hao mặc định, bộ trường tùy chỉnh) nằm ở `models`; còn từng cá thể vật lý (mã tài sản `asset_tag`, số serial, ngày mua, giá mua, bảo hành, trạng thái, vị trí) nằm ở `assets`.

---

## 3. Phân tích `app/Models/` — Thực thể, Trạng thái & Quan hệ

### 3.1. Hệ thống kế thừa Model
```text
Illuminate\Database\Eloquent\Model
 └── SnipeModel (368L - base cho toàn bộ entity, gắn Searchable/Validation/Audit cơ bản)
      ├── Depreciable (307L - tính khấu hao theo đường thẳng / tháng)
      │    ├── Asset (2,367L | 18 quan hệ)
      │    └── License (1,093L | 10 quan hệ)
      ├── AssetModel (504L | 9 quan hệ)
      ├── Category (462L | 7 quan hệ)
      ├── Statuslabel (282L | 2 quan hệ)
      ├── Location (545L | 12 quan hệ - hỗ trợ cây phân cấp parent_id)
      ├── Company (944L | 8 quan hệ - cơ chế FMCS đa đơn vị)
      ├── Department (250L | 4 quan hệ)
      ├── Maintenance (565L | 8 quan hệ)
      ├── Actionlog (1,108L | 12 quan hệ)
      └── User (2,413L | 23 quan hệ)
```

### 3.2. Cơ chế Trạng thái 4 nhóm (`Statuslabel.php`)
Snipe-IT không hardcode tên trạng thái mà chia nhãn trạng thái thành **4 loại hành vi** dựa trên 3 cột boolean (`deployable`, `pending`, `archived`):
1. **Deployable (Sẵn sàng cấp phát):** `deployable=1, pending=0, archived=0` — cho phép checkout.
2. **Pending (Đang chờ xử lý / sửa chữa):** `deployable=0, pending=1, archived=0` — không cho checkout.
3. **Undeployable (Hỏng / Không thể dùng):** `deployable=0, pending=0, archived=0` — không cho checkout.
4. **Archived (Lưu trữ / Đã thanh lý):** `deployable=0, pending=0, archived=1` — ẩn khỏi danh sách vận hành mặc định.

### 3.3. Các Trait tái sử dụng cốt lõi (`app/Models/Traits/`)
* `CompanyableTrait` / `CompanyableChildTrait`: Tự động gắn `CompanyableScope` (Global Scope) lọc dữ liệu theo đơn vị/công ty khi bật chế độ đa đơn vị (FMCS).
* `Loggable`: Tự động ghi lịch sử vào `action_logs`.
* `Acceptable`: Hỗ trợ cơ chế xác nhận bàn giao (ký nhận điện tử / chấp nhận qua email/web qua bảng `checkout_acceptances`).
* `Requestable`: Cho phép người dùng gửi yêu cầu mượn tài sản (`checkout_requests`).
* `HasAndValidatesCustomFields`: Gắn và validate các trường tùy chỉnh theo `CustomFieldset`.
* `HasUploads` / `HasImageUpload`: Đính kèm hình ảnh và file chứng từ (hóa đơn, biên bản).

---

## 4. Phân tích `app/Policies/` — Cơ chế Phân quyền & Cô lập Dữ liệu

### 4.1. Kiến trúc kế thừa Policy (24 files)
* **`SnipePermissionsPolicy` (Lớp gốc):**
  * Quy định phương thức trừu tượng `columnName()` (ví dụ `'assets'`, `'locations'`, `'departments'`).
  * Tự động cung cấp đầy đủ quyền chuẩn: `index`, `view`, `create`, `clone` (`view && create`), `update` (`edit`), `delete` (chặn xóa bản ghi đã soft-delete), `restore`, `files`, `manageFiles`, `history`, `journal`, `manage`.
  * **Hook `before()`:**
    * Nếu user có quyền `admin` $\rightarrow$ cho phép qua (nhưng vẫn bị giới hạn đơn vị bởi `CompanyableScope`).
    * Nếu `$item` là instance của `Model` $\rightarrow$ bắt buộc kiểm tra `Company::isCurrentUserHasAccess($item)` để chặn truy cập chéo đơn vị (cross-tenant).
* **`CheckoutablePermissionsPolicy` (Kế thừa `SnipePermissionsPolicy`):**
  * Áp dụng cho 5 đối tượng cấp phát được: `AssetPolicy`, `AccessoryPolicy`, `ComponentPolicy`, `ConsumablePolicy`, `LicensePolicy`.
  * Bổ sung quyền `checkout`, `checkin` (nhận `$item = null` để hỗ trợ check ở cấp class trên UI) và mở rộng `manage`.
* **`AssetPolicy`:** Bổ sung thêm `audit` (`assets.audit`) và `viewRequestable` (`assets.view.requestable`).
* **Ngoại lệ đứng độc lập:**
  * `MaintenancePolicy`: **Không kế thừa** `SnipePermissionsPolicy`; ủy quyền trực tiếp sang quyền `update` của `Asset` gắn với phiếu bảo trì (`Gate::allows('update', $maintenance->asset)`).
  * `CheckoutRequestPolicy` & `SavedSearchPolicy`: Chính sách riêng cho yêu cầu mượn và bộ lọc lưu sẵn.

### 4.2. Lưu trữ quyền (`config/permissions.php`)
* Quyền được định nghĩa dạng chuỗi phẳng `<resource>.<action>` (VD: `assets.view`, `assets.checkout`, `assets.audit`, `reports.view`, `superuser`, `admin`) và lưu dưới dạng **JSON string** trên `users` và `permission_groups`.

---

## 5. Phân tích `app/Http/Controllers/` & `app/Services/` — Luồng Nghiệp vụ Lõi

Snipe-IT tổ chức **2 cây Controller song song** có cấu trúc thư mục giống hệt nhau:
* **83 Web Controllers** (`app/Http/Controllers/`): Trả về Blade views (AdminLTE 2 / Bootstrap 3).
* **36 API Controllers** (`app/Http/Controllers/Api/`): Trả JSON thông qua 39 lớp `Transformers` (`app/Http/Transformers/`).

### 5.1. Luồng Bàn giao — Checkout (`AssetCheckoutController` + `AssetCheckoutService`)
1. Kiểm tra phân quyền `authorize('checkout', $asset)`.
2. Kiểm tra điều kiện hợp lệ: tài sản phải có `model`, vượt qua validation (`!isInvalid()`), và `availableForCheckout()` (trạng thái thuộc nhóm `deployable` và chưa gán cho ai).
3. Xác định đối tượng nhận (`User`, `Location`, hoặc `Asset`) và kiểm tra ranh giới đơn vị `canCheckoutTo($target)` trước khi ghi DB.
4. Tự động cập nhật `location_id` theo target:
   * Giao cho `Location` $\rightarrow$ lấy ID của Location đó.
   * Giao cho `Asset` $\rightarrow$ lấy `location_id` (fallback `rtd_location_id`) của Asset cha.
   * Giao cho `User` $\rightarrow$ lấy `location_id` của User.
5. Nếu giao cho `User` và tài sản có gắn `LicenseSeat` $\rightarrow$ tự động lan truyền license theo tài sản (kèm guard kiểm tra quyền tái cấp phát).
6. Ghi nhận bàn giao (`$asset->checkOut(...)`), tạo bản ghi `CheckoutAcceptance` nếu cấu hình yêu cầu ký nhận, và ghi log vào `action_logs`.

### 5.2. Luồng Thu hồi — Check-in (`AssetCheckinController`)
1. Kiểm tra `authorize('checkin', $asset)` và xác nhận tài sản đang được gán (`assignedTo != null`).
2. Gỡ liên kết người/nơi giữ (`assignedTo()->disassociate()`), xóa `expected_checkin` và `accepted`.
3. Cập nhật trạng thái mới (`status_id`) và cờ `requestable` (chỉ có ý nghĩa nếu trạng thái mới là `deployable`).
4. Reset `location_id` về vị trí gốc `rtd_location_id` (hoặc vị trí mới do người thu hồi chọn).
5. Phát sự kiện `CheckoutableCheckedIn`, hủy các `CheckoutAcceptance` đang chờ và ghi `Actionlog`.

### 5.3. Luồng Bảo trì — Maintenance (`MaintenancesController`)
1. Cho phép tạo phiếu bảo trì cho **1 hoặc nhiều tài sản cùng lúc** (`selected_assets`).
2. Lưu thông tin: nhà cung cấp (`supplier_id`), loại bảo trì (`maintenance_type_id`), có thuộc bảo hành không (`is_warranty`), chi phí (`cost`), ngày bắt đầu, ngày dự kiến hoàn thành, người phụ trách (`responsible_party_id`), ghi chú, hình ảnh và file đính kèm.
3. Khi có `completed_at` $\rightarrow$ tính thời gian xử lý và ghi log hoàn thành bảo trì vào `action_logs`.

### 5.4. Luồng Kiểm kê — Audit (`AssetsController::auditStore` & `Api\AssetsController::audit` / `bulkAudit`)
1. Kiểm tra quyền `audit` ở cả cấp class lẫn cấp instance (để chạy FMCS check).
2. Ghi nhận `last_audit_date = now()` và tính `next_audit_date` (mặc định cộng thêm `settings.audit_interval` tháng).
3. Nếu chọn `update_location = 1` $\rightarrow$ cập nhật luôn `location_id` thực tế.
4. Lưu ảnh/file minh chứng kiểm kê (`audit-<id>`) và gọi `$asset->logAudit(...)` ghi vào `action_logs`.

---

## 6. Tổng hợp 8 Lỗi Thiết kế & Nợ Kỹ thuật của Snipe-IT cần Khắc phục khi Build mới

Đây là những điểm yếu thực sự đo được trong mã nguồn Snipe-IT — là cơ sở để hệ thống mới cho **Trường ĐH Nha Trang** vượt trội hoàn toàn:

| # | Lỗi / Hạn chế thiết kế trong Snipe-IT (Bằng chứng từ source code) | Rủi ro thực tế | Cách khắc phục trong hệ thống mới (ASP.NET Core + React + PostgreSQL) |
| :-: | :--- | :--- | :--- |
| **1** | **Thiếu Foreign Key ở tầng DB:** 520 migrations / 61 bảng nhưng chỉ có **8 định nghĩa `foreign()`** | Dữ liệu mồ côi (orphan records), sai lệch toàn vẹn tham chiếu khi xóa/sửa | Tạo **100% Foreign Key + Index + Check Constraints** chuẩn trong PostgreSQL qua EF Core Migrations |
| **2** | **God Models & Fat Controllers + Trùng lặp logic Web/API:** `User.php` (2,413L), `Asset.php` (2,367L), `Api\AssetsController.php` (2,278L), `SettingsController.php` (1,697L), `ReportsController.php` (1,444L) nhưng chỉ có **5 Services** | Sửa 1 nghiệp vụ phải sửa 2 nơi (Web & API), rất dễ lệch hành vi và phát sinh bug bảo mật | Dùng **1 REST API duy nhất** (ASP.NET Core) + tách **Application/Service Layer** gọn; React SPA tiêu thụ API |
| **3** | **Custom Fields sửa thẳng Schema bảng `assets`:** Tạo cột `_snipeit_<slug>_<id>` bằng `ALTER TABLE` lúc runtime | Khóa bảng (table lock) khi có dữ liệu lớn, bảng `assets` phình to khó quản trị | Dùng cột **`JSONB`** của PostgreSQL kèm GIN index cho thông số kỹ thuật động theo từng loại thiết bị |
| **4** | **Bảng `settings` thành God-Table:** 229 alter migrations, hơn **160 cột** nhồi trong 1 bảng | Khó mở rộng cấu hình, schema nặng nề | Thiết kế bảng `SystemSettings` dạng Key-Value/Group hoặc JSONB phân nhóm rõ ràng |
| **5** | **Trạng thái dùng 3 cột boolean (`deployable`, `pending`, `archived`):** Phải chế `Statuslabel::$statusIdCache` để tránh N+1 query | Dễ sinh tổ hợp trạng thái vô nghĩa, truy vấn rườm rà | Dùng **1 cột Enum** chuẩn cho nhóm trạng thái (`Available`, `InUse`, `Maintenance`, `Broken`, `Liquidated`) |
| **6** | **Thiếu `DB::transaction` nhất quán:** Toàn bộ 119 controllers + 49 models chỉ có 32 chỗ dùng transaction (chính comment trong `AssetCheckoutController` thừa nhận không có rollback khi lỗi giữa chừng) | Lỗi giữa chừng làm lệch trạng thái tài sản và lịch sử/vị trí | Bọc **100% nghiệp vụ biến động** (Cấp phát, Điều chuyển, Thu hồi, Kiểm kê, Thanh lý) trong `IDbContextTransaction` |
| **7** | **Coupling chặt với ORM Observer (`unsetEventDispatcher()`):** Trong `auditStore()`, phải tắt cả Event Dispatcher để tránh `AssetObserver` log trùng, rồi phải tự gọi `isValid()` thủ công | Logic bị ẩn, khó debug, dễ bỏ sót validation | Ghi Audit Log tường minh ở tầng **Application Service** trong cùng Transaction, không dùng magic Observer |
| **8** | **UI cũ & Thiếu nghiệp vụ Đại học VN:** Dùng AdminLTE 2 / Bootstrap 3 + Laravel Mix; kiểm kê chỉ làm từng tài sản rời rạc; thiếu quy trình duyệt & biên bản hành chính VN; `config/permissions.php` còn bị duplicate key `assets.checkout` | Khó dùng trên điện thoại khi đi kiểm kê phòng học; thiếu biểu mẫu thực tế của trường ĐH | Xây mới bằng **React + TypeScript + Tailwind + shadcn/ui**; bổ sung **Đợt kiểm kê theo phòng (Audit Session) + Quét QR trực tiếp bằng camera điện thoại**, **Workflow duyệt báo hỏng/thanh lý**, và **Xuất biên bản PDF/Excel** |

---

## 7. Toàn bộ Cách hoạt động của Hệ thống Snipe-IT (End-to-End Workflows)

### 7.1. Luồng xử lý Request tổng thể (Request Lifecycle)

```mermaid
flowchart LR
    A["Client (Browser / API Consumer)"] --> B{"Kênh truy cập"}
    B -->|"Web UI (routes/web/*)"| C["Middleware: Auth, 2FA, Locale, Session"]
    B -->|"REST API (routes/api.php)"| D["Middleware: Passport OAuth2 / Bearer Token"]
    C --> E["Web Controller (83 files) + FormRequest"]
    D --> F["API Controller (36 files) + FormRequest"]
    E --> G["Policy Authorize (SnipePermissionsPolicy + FMCS)"]
    F --> G
    G --> H["Service / Action / Eloquent Model + CompanyableScope"]
    H --> I["Watson Validating + Observers (Asset/Maintenance/Setting)"]
    I --> J["Database (61 tables) + Actionlog + Events"]
    J -->|"Web"| K["Blade View (AdminLTE 2) / Redirect + Flash"]
    J -->|"API"| L["Transformer (39 files) -> JSON Response"]
```

* **Điểm đặc biệt của tầng Model khi chạy:**
  * Mọi truy vấn trên các model có `CompanyableTrait` tự động bị gắn Global Scope (`CompanyableScope`) để chỉ trả về bản ghi thuộc công ty/đơn vị của người dùng (khi bật FMCS).
  * Trước khi lưu DB, `Watson\Validating\ValidatingTrait` tự động kiểm tra bộ `$rules` khai báo ngay trên Model (kết hợp `UniqueUndeletedTrait` để chỉ check trùng với bản ghi chưa bị xóa mềm).
  * Khi lưu/xóa/khôi phục, 3 Observer (`AssetObserver`, `MaintenanceObserver`, `SettingObserver`) và 7 Domain Events (`CheckoutableCheckedOut`, `CheckoutableCheckedIn`, `CheckoutablesCheckedOutInBulk`, `CheckoutAccepted`, `CheckoutDeclined`, `UserMerged`) tự động kích hoạt các tác vụ phụ (cập nhật mã tự tăng, tạo đơn hàng `Order`/`OrderItem`, tính ngày EOL, gửi email thông báo).

---

### 7.2. Cơ chế CRUD chi tiết (Thêm / Xem / Sửa / Xóa / Khôi phục / Nhân bản / Hàng loạt)

#### (A) Thêm mới — Create & Multi-Create (`AssetsController::store`)
1. **Hỗ trợ tạo 1 hoặc nhiều tài sản cùng lúc:** Form nhận mảng `asset_tags[]` và `serials[]`, lặp tạo từng `Asset` bên trong `DB::beginTransaction()`.
2. **Ràng buộc theo Model:** Nếu `AssetModel.require_serial == 1` mà thiếu serial $\rightarrow$ chặn ngay trước khi mở transaction.
3. **Tự động tính toán lúc tạo:**
   * Gán `company_id` theo đơn vị của người tạo (`Company::getIdForCurrentUser()`).
   * Tự tính `next_audit_date = now() + settings.audit_interval` tháng.
   * Nếu **không** checkout ngay lúc tạo $\rightarrow$ gán `location_id = rtd_location_id`.
   * `AssetObserver::saving()` tự tính `asset_eol_date = purchase_date + model.eol` tháng.
4. **Checkout ngay khi tạo (tùy chọn):** Nếu có chọn `assigned_user` / `assigned_asset` / `assigned_location`, gọi thẳng `$asset->checkOut(...)` ngay trong cùng transaction.
5. **Hậu xử lý (`AssetObserver::created`):**
   * Sau khi DB commit (`DB::afterCommit`), tự động cập nhật `settings.next_auto_tag_base` tăng lên để sinh mã tài sản tiếp theo.
   * Tự động tạo bản ghi `Order` và `OrderItem` để phục vụ thống kê mua sắm.

#### (B) Xem, Tìm kiếm & Lọc (`Index / Show / Search`)
* **Danh sách (Index):** Trang Web chỉ render khung bảng rỗng; dữ liệu thực tế gọi AJAX sang REST API (`/api/v1/hardware`) qua Bootstrap Table (`DatatablesTransformer`) hỗ trợ phân trang, sắp xếp, lọc theo trạng thái (`RTD`, `Deployed`, `Pending`, `Undeployable`, `Archived`, `Deleted`), tìm nhanh theo `asset_tag` (`getAssetByTag`) hoặc `serial` (`getAssetBySerial`).
* **Lưu bộ lọc (`SavedSearch`):** Cho phép lưu lại các chuỗi query lọc phức tạp để dùng lại.

#### (C) Cập nhật & Sửa hàng loạt (`update` & `BulkAssetsController`)
* **Tự động Check-in khi đổi trạng thái không dùng được:** Trong `AssetsController::update()`, nếu người dùng đổi `status_id` sang nhóm `archived` hoặc `undeployable` mà tài sản đang được gán cho ai đó (`assignedTo != null`), hệ thống **tự động thu hồi** (`assigned_to = null`, `assigned_type = null`, cập nhật `last_checkin`) và phát sự kiện `CheckoutableCheckedIn`.
* **Đồng bộ đơn hàng (`AssetObserver::updated`):** Nếu sửa `purchase_cost` hoặc `order_number`, tự động cập nhật sang `OrderItem`/`Order` tương ứng và dọn `Order` cũ nếu không còn dòng nào trỏ tới.
* **Cập nhật hàng loạt (`BulkAssetsController`):** Cho phép chọn nhiều tài sản trên bảng để đổi chung trạng thái, vị trí, đơn vị, ngày mua, hoặc xóa/checkout hàng loạt.

#### (D) Nhân bản (`getClone`)
* Yêu cầu quyền `clone` (tự động ghép `view && create`).
* Sao chép toàn bộ thuộc tính của tài sản gốc (model, nhà cung cấp, vị trí, custom fields, tùy chọn copy file ảnh với tiền tố `clone-<timestamp>-`) nhưng **xóa trắng** `id`, `asset_tag`, `serial`, `assigned_to`, `deleted_at` để người dùng nhập mã mới.

#### (E) Xóa mềm, Khôi phục & Xóa vĩnh viễn (`destroy` / `restore` / `purge`)
1. **Xóa mềm (`AssetsController::destroy`):**
   * Kiểm tra quyền `delete` (chặn nếu đã có `deleted_at`).
   * **Tự động thu hồi trước khi xóa:** Nếu tài sản đang được gán (`$asset->assignedTo`), hệ thống gọi `$asset->checkIn(auth()->user(), 'Checkin on delete')` rồi mới gọi `$asset->delete()` (ghi `deleted_at`).
   * **Giữ nguyên file ảnh trên đĩa** để nếu sau này khôi phục thì không bị mất ảnh.
   * `AssetObserver::deleting()` xóa các liên kết đồng bộ ngoài trong `asset_external_sources`.
   * Nhờ `UniqueUndeletedTrait`, `asset_tag` của bản ghi đã xóa mềm có thể được tái sử dụng cho tài sản mới.
2. **Xóa danh mục cha (Action classes `app/Actions/*/Destroy*Action.php`):**
   * Các danh mục như `Category`, `Company`, `Department`, `Depreciation`, `Manufacturer`, `Statuslabel`, `Supplier` đều có class `Destroy*Action` riêng để kiểm tra xem còn tài sản/dữ liệu con tham chiếu hay không trước khi cho phép xóa (vì tầng DB thiếu Foreign Key).
3. **Khôi phục (`restore`):**
   * Yêu cầu quyền `delete`; khôi phục `deleted_at = null`, đồng thời `AssetObserver::restoring()` khôi phục lại các sự kiện đặt lịch (`CalendarEvent`) liên quan.
4. **Xóa vĩnh viễn (`php artisan snipeit:purge`):**
   * Chạy qua Console Command `Purge.php` để xóa cứng khỏi DB các bản ghi đã soft-delete và dọn sạch file ảnh/đính kèm trên storage.

---

### 7.3. Vòng đời Đầy đủ của Tài sản & Luồng Yêu cầu / Ký nhận (Request & Acceptance)

```mermaid
stateDiagram-v2
    [*] --> ReadyToDeploy: Tạo mới (Status = Deployable)
    ReadyToDeploy --> Requested: User gửi yêu cầu mượn (CheckoutRequest)
    Requested --> ReadyToDeploy: Hủy yêu cầu (CancelCheckoutRequestAction)
    Requested --> PendingAcceptance: Admin duyệt & Checkout (có bật EULA/Ký nhận)
    ReadyToDeploy --> PendingAcceptance: Admin Checkout trực tiếp (có bật ký nhận)
    ReadyToDeploy --> Deployed: Admin Checkout trực tiếp (không cần ký nhận)
    PendingAcceptance --> Deployed: User ký nhận / Accept (CheckoutAccepted)
    PendingAcceptance --> ReadyToDeploy: User từ chối / Decline (CheckoutDeclined)
    Deployed --> Audited: Kiểm kê định kỳ (auditStore -> cập nhật last/next_audit_date)
    Audited --> Deployed
    Deployed --> Maintenance: Tạo phiếu bảo trì/sửa chữa (MaintenancesController)
    Maintenance --> Deployed: Hoàn tất bảo trì (completed_at)
    Deployed --> ReadyToDeploy: Check-in thu hồi (reset về rtd_location_id)
    ReadyToDeploy --> UndeployableOrArchived: Hỏng / Thanh lý / Lưu trữ
    Deployed --> UndeployableOrArchived: Đổi trạng thái -> Tự động Check-in
    UndeployableOrArchived --> SoftDeleted: Xóa mềm (deleted_at)
    SoftDeleted --> ReadyToDeploy: Restore
    SoftDeleted --> [*]: Purge (Xóa vĩnh viễn)
```

* **Luồng Yêu cầu mượn (`CheckoutRequest`):** Người dùng thường vào trang tài sản có cờ `requestable = 1` (`ViewAssetsController`) bấm gửi yêu cầu $\rightarrow$ tạo bản ghi `checkout_requests` $\rightarrow$ Admin thấy danh sách chờ duyệt tại `/requests` và bấm Checkout (tự động đóng request qua `FulfillCheckoutRequestAction`).
* **Luồng Ký nhận điện tử (`Account\AcceptanceController`):**
  * Khi checkout tài sản thuộc danh mục có yêu cầu EULA hoặc bật `require_accept_signature`, hệ thống tạo bản ghi `CheckoutAcceptance` trạng thái pending và gửi email kèm link xác nhận.
  * Người nhận mở link (hoặc ký trực tiếp tại chỗ qua chế độ `signInPlace`), vẽ chữ ký trên canvas (`signature_output` giới hạn 2MB) và bấm **Accept** hoặc **Decline** $\rightarrow$ phát sự kiện `CheckoutAccepted` / `CheckoutDeclined`, lưu chữ ký PDF và ghi vào `action_logs`.

---

### 7.4. Cách hoạt động của các Nhóm Kho phụ trợ & Tiện ích
1. **Accessories (Phụ kiện — chuột, bàn phím, sạc):** Quản lý theo tổng số lượng (`qty`) và số lượng còn lại; checkout từng món cho `User` (lưu bảng `accessories_users`), có thể check-in lại.
2. **Consumables (Vật tư tiêu hao — mực in, giấy, cáp):** Quản lý theo `qty`; checkout cho `User` (lưu bảng `consumables_users`), **không có check-in** (cấp phát là tiêu hao luôn).
3. **Components (Linh kiện — RAM, SSD, pin):** Quản lý theo `qty`; checkout gắn trực tiếp vào một **`Asset`** cụ thể (lưu bảng `components_assets`), có thể tháo ra (check-in) về kho.
4. **Licenses & License Seats (Bản quyền phần mềm):** Một `License` có `N` ghế (`license_seats`); mỗi ghế gán độc lập cho `User` và/hoặc `Asset`. Khi `Asset` đổi chủ, `AssetCheckoutService::propagateLicenseSeats()` tự động chuyển luôn bản quyền đi kèm (nếu license cho phép `reassignable`).
5. **Predefined Kits (Bộ thiết bị chuẩn):** Nhóm sẵn danh sách Models + Accessories + Consumables + Licenses để cấp phát đồng loạt 1 lần cho nhân sự mới qua `PredefinedKitCheckoutService`.
6. **Mã vạch, QR Code & In tem nhãn (`QrCodeController`, `LabelsController`, `AssetsController::getLabel`):** Tự sinh ảnh QR (chứa URL chi tiết tài sản) và Barcode 1D theo `asset_tag`, kết xuất bố cục in tem hàng loạt (hỗ trợ hàng chục khổ giấy Brother/Dymo/Zebra/Avery).
7. **Import/Export & Báo cáo (`ImportController`, `ReportsController`):** Nhập dữ liệu hàng loạt từ CSV (Livewire Importer); xuất báo cáo tùy biến (Custom Asset Report), báo cáo khấu hao (Depreciation), báo cáo lịch sử hoạt động (Activity), báo cáo tài sản chưa ký nhận (Unaccepted) và báo cáo sắp đến hạn kiểm kê.

---

### 7.5. Hệ thống Tác vụ nền & Cronjob (`app/Console/Commands/` — 61 Commands)
Snipe-IT vận hành các tác vụ định kỳ qua Laravel Scheduler:
* **Cảnh báo tự động:** `SendExpirationAlerts` (sắp hết bảo hành/license), `SendUpcomingAuditReport` (sắp đến hạn kiểm kê), `SendExpectedCheckinAlerts` (quá hạn trả tài sản), `SendAcceptanceReminder` (nhắc ký nhận), `SendInventoryAlerts` (tồn kho dưới ngưỡng `min_amt`).
* **Đồng bộ & Sao lưu:** `LdapSync` (đồng bộ tài khoản LDAP/AD), `PullInventory` / `PushInventory`, `SystemBackup`, `Purge` (dọn sạch bản ghi đã xóa mềm).
* **Lệnh "chữa cháy" dữ liệu (minh chứng thêm cho lỗi thiếu FK & Transaction ở mục 6):** Tồn tại hàng loạt lệnh sửa lỗi dữ liệu mồ côi/lệch trạng thái như `CleanupOrphanActionLogs`, `FixMismatchedAssetsAndLogs`, `FixupAssignedToWithoutAssignedType`, `FixUpAssignedTypeWithoutAssignedTo`, `CleanIncorrectCheckoutAcceptances`, `SyncAssetCounters`.

