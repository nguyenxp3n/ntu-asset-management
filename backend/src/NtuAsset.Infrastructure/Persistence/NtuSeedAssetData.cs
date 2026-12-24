using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Infrastructure.Persistence;

public static class NtuSeedAssetData
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.AssetCategoriesSet.AnyAsync(ct))
            return;

        var units = await db.OrganizationUnitsSet.ToDictionaryAsync(u => u.Code, ct);
        var locs = await db.LocationsSet.ToDictionaryAsync(l => l.Code, ct);
        var admin = await db.UsersSet.FirstAsync(u => u.EmployeeCode == "ADMIN01", ct);
        var staff = await db.UsersSet.FirstAsync(u => u.EmployeeCode == "GV001", ct);
        var ktvCntt = await db.UsersSet.FirstOrDefaultAsync(u => u.EmployeeCode == "KTV_CNTT", ct);

        // 1. 7 Danh mục chuẩn QĐ 686 (Hữu hình, Công trình, Vô hình, Vật tiêu hao, Tài nguyên)
        var catIt = new AssetCategory
        {
            Code = "CAT_IT",
            Name = "Máy tính & Thiết bị CNTT",
            AssetClass = AssetClass.TANGIBLE,
            IsBuildingOrFacility = false,
            DefaultDepreciationRate = 20m,
            DefaultUsefulLifeMonths = 60,
            SpecSchemaJson = JsonDocument.Parse("""{"cpu":"string","ram":"string","storage":"string","ip":"string"}""")
        };
        var catLab = new AssetCategory
        {
            Code = "CAT_LAB",
            Name = "Máy móc, Thiết bị chuyên dùng Phòng Thí nghiệm",
            AssetClass = AssetClass.TANGIBLE,
            IsBuildingOrFacility = false,
            DefaultDepreciationRate = 12.5m,
            DefaultUsefulLifeMonths = 96,
            SpecSchemaJson = JsonDocument.Parse("""{"power":"string","calibrationCycle":"string"}""")
        };
        var catVehicle = new AssetCategory
        {
            Code = "CAT_VEHICLE",
            Name = "Phương tiện vận tải (Xe ô tô công)",
            AssetClass = AssetClass.TANGIBLE,
            IsBuildingOrFacility = false,
            DefaultDepreciationRate = 10m,
            DefaultUsefulLifeMonths = 120,
            SpecSchemaJson = JsonDocument.Parse("""{"plateNumber":"string","seats":"number"}""")
        };
        var catBuilding = new AssetCategory
        {
            Code = "CAT_BUILDING",
            Name = "Nhà làm việc, Giảng đường & Công trình sự nghiệp",
            AssetClass = AssetClass.TANGIBLE,
            IsBuildingOrFacility = true, // Xét ngưỡng 500 triệu Bộ GD&ĐT (BR-06)
            DefaultDepreciationRate = 4m,
            DefaultUsefulLifeMonths = 300,
            SpecSchemaJson = JsonDocument.Parse("""{"areaM2":"number","floors":"number"}""")
        };
        var catSoftware = new AssetCategory
        {
            Code = "CAT_SOFTWARE",
            Name = "Phần mềm ứng dụng & Cơ sở dữ liệu",
            AssetClass = AssetClass.INTANGIBLE,
            DefaultDepreciationRate = 20m,
            DefaultUsefulLifeMonths = 60
        };
        var catConsumable = new AssetCategory
        {
            Code = "CAT_CONSUMABLE",
            Name = "Hóa chất, Sinh phẩm & Vật tư tiêu hao",
            AssetClass = AssetClass.CONSUMABLE,
            DefaultDepreciationRate = 0m,
            DefaultUsefulLifeMonths = 12
        };
        var catResource = new AssetCategory
        {
            Code = "CAT_RESOURCE",
            Name = "Đất đai & Tài nguyên kiểm kê hiện vật",
            AssetClass = AssetClass.NATURAL_RESOURCE,
            DefaultDepreciationRate = 0m,
            DefaultUsefulLifeMonths = 0
        };

        db.AssetCategoriesSet.AddRange(catIt, catLab, catVehicle, catBuilding, catSoftware, catConsumable, catResource);

        // 2. 4 Nhóm Tiêu chuẩn Định mức (Điều 5 QĐ 686)
        var qIt = new QuotaStandard
        {
            Code = "DM_PC_01",
            Name = "Định mức máy tính làm việc theo QĐ 15/2025/QĐ-TTg",
            QuotaCategory = QuotaCategory.GENERAL_EQUIPMENT,
            AssetCategoryId = catIt.Id,
            MaxQuantityPerUnit = 30,
            MaxUnitPrice = 25_000_000m
        };
        var qLab = new QuotaStandard
        {
            Code = "DM_LAB_01",
            Name = "Định mức thiết bị chuyên dùng GD&ĐT (Phòng Lab)",
            QuotaCategory = QuotaCategory.EDU_SPECIALIZED_EQUIPMENT,
            AssetCategoryId = catLab.Id,
            MaxQuantityPerUnit = 15,
            MaxUnitPrice = 300_000_000m
        };
        var qCar = new QuotaStandard
        {
            Code = "DM_XE_01",
            Name = "Định mức xe ô tô công phục vụ công tác chung",
            QuotaCategory = QuotaCategory.VEHICLE,
            AssetCategoryId = catVehicle.Id,
            MaxQuantityPerUnit = 2,
            MaxUnitPrice = 950_000_000m
        };
        var qNtu = new QuotaStandard
        {
            Code = "DM_NTU_PCCC",
            Name = "Định mức nội bộ thiết bị an ninh & PCCC NTU",
            QuotaCategory = QuotaCategory.NTU_CUSTOM,
            AssetCategoryId = catIt.Id,
            MaxQuantityPerUnit = 50,
            MaxUnitPrice = 15_000_000m
        };
        db.QuotaStandardsSet.AddRange(qIt, qLab, qCar, qNtu);

        // 3. 6 AssetModels
        var modPc = new AssetModel
        {
            Code = "MOD_PC_DELL",
            Name = "Dell OptiPlex 7020 Tower",
            CategoryId = catIt.Id,
            Manufacturer = "Dell Technologies",
            MaintenanceIntervalDays = 180,
            DefaultSpecsJson = JsonDocument.Parse("""{"cpu":"Core i7-14700","ram":"32GB","storage":"1TB NVMe"}""")
        };
        var modServer = new AssetModel
        {
            Code = "MOD_SRV_HPE",
            Name = "HPE ProLiant DL380 Gen11 (Máy chủ nội bộ)",
            CategoryId = catIt.Id,
            Manufacturer = "Hewlett Packard Enterprise",
            MaintenanceIntervalDays = 90
        };
        var modLab = new AssetModel
        {
            Code = "MOD_LAB_SCOPE",
            Name = "Kính hiển vi huỳnh quang Olympus BX53",
            CategoryId = catLab.Id,
            Manufacturer = "Olympus Japan",
            MaintenanceIntervalDays = 120
        };
        var modCar = new AssetModel
        {
            Code = "MOD_CAR_FORTUNER",
            Name = "Toyota Fortuner 2.4 AT (Xe công vụ)",
            CategoryId = catVehicle.Id,
            Manufacturer = "Toyota",
            MaintenanceIntervalDays = 90
        };
        var modBuilding = new AssetModel
        {
            Code = "MOD_BLDG_G1",
            Name = "Khối Nhà làm việc & Giảng đường tiêu chuẩn",
            CategoryId = catBuilding.Id,
            Manufacturer = "Xây dựng cơ bản",
            MaintenanceIntervalDays = 365
        };
        var modLand = new AssetModel
        {
            Code = "MOD_LAND_NTU",
            Name = "Khuôn viên đất cơ sở hoạt động sự nghiệp",
            CategoryId = catResource.Id,
            Manufacturer = "Nhà nước giao"
        };
        db.AssetModelsSet.AddRange(modPc, modServer, modLab, modCar, modBuilding, modLand);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);

        // 4. 8 Tài sản mẫu thực tế NTU (bao phủ đủ các kịch bản test BR-02, BR-05, BR-06, BR-11, BR-15)
        var assets = new List<Asset>
        {
            // (1) Trong kho chờ cấp phát (WF-02)
            new()
            {
                AssetCode = "NTU-IT-2026-001", QrCode = "NTU-QR-NTU-IT-2026-001",
                Name = "Máy tính Dell OptiPlex 7020 #01 (Mới nhập kho)",
                ModelId = modPc.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.IN_STOCK,
                FundingSource = FundingSource.INVESTMENT_PURCHASE, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["P_HTCNTT"].Id, HomeLocationId = locs["KHO_HTCNTT"].Id, CurrentLocationId = locs["KHO_HTCNTT"].Id,
                OriginalCost = 22_500_000m, DepreciationRate = 20m, RemainingValue = 22_500_000m,
                PurchaseYear = 2026,
                CustomSpecsJson = JsonDocument.Parse("""{"cpu":"Core i7-14700","ram":"32GB","storage":"1TB NVMe"}""")
            },
            // (2) Trong kho chờ cấp phát (WF-02)
            new()
            {
                AssetCode = "NTU-IT-2026-002", QrCode = "NTU-QR-NTU-IT-2026-002",
                Name = "Máy tính Dell OptiPlex 7020 #02 (Mới nhập kho)",
                ModelId = modPc.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.IN_STOCK,
                FundingSource = FundingSource.INVESTMENT_PURCHASE, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["P_HTCNTT"].Id, HomeLocationId = locs["KHO_HTCNTT"].Id, CurrentLocationId = locs["KHO_HTCNTT"].Id,
                OriginalCost = 22_500_000m, DepreciationRate = 20m, RemainingValue = 22_500_000m,
                PurchaseYear = 2026,
                CustomSpecsJson = JsonDocument.Parse("""{"cpu":"Core i7-14700","ram":"32GB","storage":"1TB NVMe"}""")
            },
            // (3) Đang sử dụng tại Khoa CNTT (G8.301) - dùng test điều chuyển nội bộ / liên ĐV
            new()
            {
                AssetCode = "NTU-IT-2024-010", QrCode = "NTU-QR-NTU-IT-2024-010",
                Name = "Máy trạm Thực hành AI G8.301-01",
                ModelId = modPc.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.IN_USE,
                FundingSource = FundingSource.SCIENCE_TECH_PROJECT, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["K_CNTT"].Id, HomeLocationId = locs["G8_301"].Id, CurrentLocationId = locs["G8_301"].Id,
                AssignedUserId = staff.Id, OperatorUserId = ktvCntt?.Id, QuotaStandardId = qIt.Id,
                OriginalCost = 38_000_000m, DepreciationRate = 20m, AccumulatedDepreciation = 15_200_000m, RemainingValue = 22_800_000m,
                PutInUseDate = today.AddYears(-2), NextMaintenanceDueDate = today.AddDays(10),
                CustomSpecsJson = JsonDocument.Parse("""{"cpu":"Core i9","ram":"64GB","gpu":"RTX 4080","ip":"10.20.30.101"}""")
            },
            // (4) Thiết bị Lab chuyên dùng tại TT NC&PTCNC (Đơn vị hạch toán độc lập)
            new()
            {
                AssetCode = "NTU-LAB-2023-005", QrCode = "NTU-QR-NTU-LAB-2023-005",
                Name = "Kính hiển vi huỳnh quang Olympus BX53 #05",
                ModelId = modLab.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.IN_USE,
                FundingSource = FundingSource.SPONSORSHIP_DONATION_JV, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["TT_NCPTCNC"].Id, HomeLocationId = locs["LAB_CNC01"].Id, CurrentLocationId = locs["LAB_CNC01"].Id,
                QuotaStandardId = qLab.Id,
                OriginalCost = 285_000_000m, DepreciationRate = 12.5m, AccumulatedDepreciation = 106_875_000m, RemainingValue = 178_125_000m,
                PutInUseDate = today.AddYears(-3), NextMaintenanceDueDate = today.AddDays(45),
                InsurancePolicyNo = "BH-PVI-2026-099", InsuranceExpiry = today.AddDays(25),
                CustomSpecsJson = JsonDocument.Parse("""{"origin":"Japan","serial":"OLY-88291"}""")
            },
            // (5) Tài sản đang CHO THUÊ (IsUnderLeaseOrJv = true) -> Test CHẶN CỨNG BR-05 khi điều chuyển!
            new()
            {
                AssetCode = "NTU-AUX-2024-001", QrCode = "NTU-QR-NTU-AUX-2024-001",
                Name = "Không gian mặt bằng dịch vụ Căn-tin khu G1 (Đang cho thuê)",
                ModelId = modBuilding.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.LEASED_OR_JV,
                FundingSource = FundingSource.STATE_ASSIGNED, UsagePurpose = UsagePurpose.COMMERCIAL_LEASE_JV,
                ManagingUnitId = units["P_HTCNTT"].Id, HomeLocationId = locs["G1"].Id, CurrentLocationId = locs["G1"].Id,
                OriginalCost = 420_000_000m, DepreciationRate = 4m, AccumulatedDepreciation = 33_600_000m, RemainingValue = 386_400_000m,
                PutInUseDate = today.AddYears(-2), IsUnderLeaseOrJv = true,
                CustomSpecsJson = JsonDocument.Parse("""{"areaM2":180,"contractStatus":"ACTIVE_LEASE"}""")
            },
            // (6) Công trình nguyên giá >= 500 TRIỆU -> Test phân cấp Bộ GD&ĐT (BR-06 - Điều 28.3.a)!
            new()
            {
                AssetCode = "NTU-BLDG-2010-G6", QrCode = "NTU-QR-NTU-BLDG-2010-G6",
                Name = "Khối Giảng đường G6 cũ (Nguyên giá >= 500 triệu)",
                ModelId = modBuilding.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.IN_USE,
                FundingSource = FundingSource.STATE_ASSIGNED, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["P_HTCNTT"].Id, HomeLocationId = locs["G6"].Id, CurrentLocationId = locs["G6"].Id,
                OriginalCost = 8_500_000_000m, DepreciationRate = 4m, AccumulatedDepreciation = 5_440_000_000m, RemainingValue = 3_060_000_000m,
                PutInUseDate = new DateOnly(2010, 9, 1),
                CustomSpecsJson = JsonDocument.Parse("""{"areaM2":2400,"floors":4}""")
            },
            // (7) Tài sản BÍ MẬT NHÀ NƯỚC (IsStateSecret = true) -> Test ẩn tuyệt đối BR-11!
            new()
            {
                AssetCode = "NTU-SEC-2025-001", QrCode = "NTU-QR-NTU-SEC-2025-001",
                Name = "Máy chủ lưu trữ mật mã & Hồ sơ bảo mật cấp Trường",
                ModelId = modServer.Id, AssetClass = AssetClass.TANGIBLE, Status = AssetStatus.IN_USE,
                FundingSource = FundingSource.INVESTMENT_PURCHASE, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["P_HTCNTT"].Id, HomeLocationId = locs["G1"].Id, CurrentLocationId = locs["G1"].Id,
                OriginalCost = 195_000_000m, DepreciationRate = 20m, AccumulatedDepreciation = 39_000_000m, RemainingValue = 156_000_000m,
                PutInUseDate = today.AddYears(-1), IsStateSecret = true,
                CustomSpecsJson = JsonDocument.Parse("""{"classification":"STATE_SECRET","rack":"R01-U04"}""")
            },
            // (8) Tài sản là Tài nguyên kiểm kê hiện vật (Điều 4.3)
            new()
            {
                AssetCode = "NTU-RES-LAND-01", QrCode = "NTU-QR-NTU-RES-LAND-01",
                Name = "Khuôn viên đất Cơ sở 1 — Số 02 Nguyễn Đình Chiểu, Nha Trang",
                ModelId = modLand.Id, AssetClass = AssetClass.NATURAL_RESOURCE, Status = AssetStatus.IN_USE,
                FundingSource = FundingSource.STATE_ASSIGNED, UsagePurpose = UsagePurpose.DIRECT_MISSION,
                ManagingUnitId = units["NTU"].Id,
                OriginalCost = 0m, DepreciationRate = 0m, RemainingValue = 0m,
                PurchaseYear = 2026,
                IsPhysicalInventoryOnly = true,
                CustomSpecsJson = JsonDocument.Parse("""{"areaHectares":22.5,"address":"02 Nguyen Dinh Chieu, Nha Trang"}""")
            }
        };
        db.AssetsSet.AddRange(assets);

        // 5. Hồ sơ pháp lý mẫu có truy vết nơi lưu bản cứng (BR-22)
        db.AssetDocumentsSet.Add(new AssetDocument
        {
            AssetId = assets[3].Id,
            DocType = "HANDOVER_MINUTES",
            FileName = "BienBan_TiepNhan_TaiTro_OlympusBX53.pdf",
            FileUrl = "/uploads/docs/bb-olympus-bx53.pdf",
            PhysicalArchiveUnitId = units["P_TC"].Id,
            ArchiveLocationNote = "Tủ hồ sơ kế toán tài sản số 03 - Phòng Tài chính",
            UploadedById = admin.Id
        });

        // 6. 2 Lô Vật tiêu hao (1 lô bình thường, 1 lô đã hết hạn để test hủy bỏ BR-09)
        db.ConsumableBatchesSet.AddRange(
            new ConsumableBatch
            {
                BatchCode = "VTH-2026-A4",
                Name = "Giấy in Double A A4 80gsm",
                CategoryId = catConsumable.Id,
                UnitId = units["P_HTCNTT"].Id,
                IsConsumedOnUse = true,
                QuantityOnHand = 120,
                MeasureUnit = "Ram",
                ExpiryDate = today.AddYears(2),
                UnitPrice = 85_000m
            },
            new ConsumableBatch
            {
                BatchCode = "VTH-LAB-EXP01",
                Name = "Bộ hóa chất chuẩn độ sinh phẩm pH (Đã hết hạn)",
                CategoryId = catConsumable.Id,
                UnitId = units["TT_NCPTCNC"].Id,
                IsConsumedOnUse = true,
                QuantityOnHand = 15,
                MeasureUnit = "Bộ",
                ExpiryDate = today.AddDays(-20),
                UnitPrice = 320_000m
            });

        // 7. 2 Bản quyền phần mềm (Điều 7.1.b)
        db.SoftwareLicensesSet.AddRange(
            new SoftwareLicense
            {
                Code = "SW-MATLAB-2026",
                Name = "MATLAB Campus-Wide Suite (NTU)",
                Vendor = "MathWorks",
                LicenseKeyMasked = "MW-NTU-****-8821",
                TotalSeats = 200,
                ExpiryDate = today.AddDays(25),
                OriginalCost = 350_000_000m,
                ManagingUnitId = units["P_HTCNTT"].Id
            },
            new SoftwareLicense
            {
                Code = "SW-M365-EDU",
                Name = "Microsoft 365 Education A3 (Cán bộ & Giảng viên)",
                Vendor = "Microsoft",
                LicenseKeyMasked = "MS-EDU-****-4410",
                TotalSeats = 800,
                ExpiryDate = today.AddYears(1),
                OriginalCost = 280_000_000m,
                ManagingUnitId = units["P_HTCNTT"].Id
            });

        await db.SaveChangesAsync(ct);
    }
}
