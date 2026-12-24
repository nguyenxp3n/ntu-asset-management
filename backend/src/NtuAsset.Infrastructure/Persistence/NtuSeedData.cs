using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Infrastructure.Persistence;

public static class NtuSeedData
{
    public static async Task SeedAsync(AppDbContext db, IPasswordHasherService hasher, CancellationToken ct = default)
    {
        if (await db.OrganizationUnitsSet.AnyAsync(ct))
            return;

        // 1. Cơ cấu tổ chức thực tế Trường ĐH Nha Trang theo QĐ 686/2026 & QĐ 100/2026
        var ntu = new OrganizationUnit { Code = "NTU", Name = "Trường Đại học Nha Trang", Level = UnitLevel.UNIVERSITY };
        db.OrganizationUnitsSet.Add(ntu);

        var bgh = new OrganizationUnit { Code = "BGH", Name = "Ban Giám hiệu", ParentUnitId = ntu.Id, Level = UnitLevel.AFFILIATED_UNIT };
        var htcntt = new OrganizationUnit { Code = "P_HTCNTT", Name = "Phòng Hạ tầng và Công nghệ thông tin", ParentUnitId = ntu.Id, Level = UnitLevel.AFFILIATED_UNIT };
        var ptc = new OrganizationUnit { Code = "P_TC", Name = "Phòng Tài chính", ParentUnitId = ntu.Id, Level = UnitLevel.AFFILIATED_UNIT };
        var vpt = new OrganizationUnit { Code = "VP_TRUONG", Name = "Văn phòng Trường", ParentUnitId = ntu.Id, Level = UnitLevel.AFFILIATED_UNIT };
        var ncptcnc = new OrganizationUnit
        {
            Code = "TT_NCPTCNC",
            Name = "Trung tâm Nghiên cứu và Phát triển Công nghệ cao",
            ParentUnitId = ntu.Id,
            Level = UnitLevel.AFFILIATED_UNIT,
            IsIndependentAccounting = true
        };
        var tcnKtcn = new OrganizationUnit { Code = "TCN_KTCN", Name = "Trường Kỹ thuật và Công nghệ", ParentUnitId = ntu.Id, Level = UnitLevel.AFFILIATED_UNIT };
        var kKt = new OrganizationUnit { Code = "K_KT", Name = "Khoa Kinh tế", ParentUnitId = ntu.Id, Level = UnitLevel.AFFILIATED_UNIT };
        var vNtts = new OrganizationUnit
        {
            Code = "V_NTTS",
            Name = "Viện Nuôi trồng Thủy sản",
            ParentUnitId = ntu.Id,
            Level = UnitLevel.AFFILIATED_UNIT,
            IsIndependentAccounting = true
        };

        db.OrganizationUnitsSet.AddRange(bgh, htcntt, ptc, vpt, ncptcnc, tcnKtcn, kKt, vNtts);

        // Cấp 2: Khoa trực thuộc Trường chuyên ngành
        var kCntt = new OrganizationUnit { Code = "K_CNTT", Name = "Khoa Công nghệ thông tin", ParentUnitId = tcnKtcn.Id, Level = UnitLevel.SUB_UNIT };
        var bmHt = new OrganizationUnit { Code = "BM_HTTT", Name = "Bộ môn Hệ thống thông tin", ParentUnitId = kCntt.Id, Level = UnitLevel.SUB_UNIT };
        db.OrganizationUnitsSet.AddRange(kCntt, bmHt);

        // 2. Hệ thống Tòa nhà thực tế NTU: G1 - G8, NDN (Nhà Đa năng) & Kho Trung tâm
        var g1 = new Location { Code = "G1", Name = "Tòa nhà G1", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g2 = new Location { Code = "G2", Name = "Tòa nhà G2", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g3 = new Location { Code = "G3", Name = "Tòa nhà G3", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g4 = new Location { Code = "G4", Name = "Tòa nhà G4", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g5 = new Location { Code = "G5", Name = "Tòa nhà G5", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g6 = new Location { Code = "G6", Name = "Tòa nhà G6", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g7 = new Location { Code = "G7", Name = "Tòa nhà G7", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var g8 = new Location { Code = "G8", Name = "Tòa nhà G8 (Khu Thực hành CNTT)", UnitId = kCntt.Id, LocationType = LocationType.BUILDING };
        var ndn = new Location { Code = "NDN", Name = "Nhà Đa năng (NDN)", UnitId = htcntt.Id, LocationType = LocationType.BUILDING, IsSharedFacility = true };
        var khoTrungTam = new Location { Code = "KHO_HTCNTT", Name = "Kho Tài sản Trung tâm (Phòng HT&CNTT)", UnitId = htcntt.Id, LocationType = LocationType.WAREHOUSE };
        db.LocationsSet.AddRange(g1, g2, g3, g4, g5, g6, g7, g8, ndn, khoTrungTam);

        var ht1 = new Location { Code = "NDN_101", Name = "Hội trường số 1 (NDN.101)", UnitId = htcntt.Id, ParentLocationId = ndn.Id, LocationType = LocationType.ROOM, IsSharedFacility = true };
        var pG3 = new Location { Code = "G3_301", Name = "Phòng học G3.301", UnitId = htcntt.Id, ParentLocationId = g3.Id, LocationType = LocationType.ROOM, IsSharedFacility = true };
        var labAi = new Location { Code = "G8_301", Name = "Phòng Lab AI & Hệ thống thông tin (G8.301)", UnitId = kCntt.Id, ParentLocationId = g8.Id, LocationType = LocationType.LAB };
        var labNet = new Location { Code = "G8_302", Name = "Phòng Thực hành Mạng & An ninh (G8.302)", UnitId = kCntt.Id, ParentLocationId = g8.Id, LocationType = LocationType.LAB };
        var labCnc = new Location { Code = "LAB_CNC01", Name = "Phòng Thí nghiệm Công nghệ cao 01", UnitId = ncptcnc.Id, ParentLocationId = ndn.Id, LocationType = LocationType.LAB, IsSharedFacility = true };
        db.LocationsSet.AddRange(ht1, pG3, labAi, labNet, labCnc);

        // 3. 9 Tài khoản mẫu đại diện đầy đủ 8 Vai trò NTU (Mật khẩu demo: Ntu@2026)
        User MakeUser(string code, string name, string email, Guid unitId, SystemRole[] roles,
            bool mustChange = false, DateTimeOffset? validFrom = null, DateTimeOffset? validTo = null)
        {
            var u = new User
            {
                EmployeeCode = code,
                FullName = name,
                Email = email,
                UnitId = unitId,
                IsActive = true,
                MustChangePassword = mustChange
            };
            u.PasswordHash = hasher.HashPassword(u, "Ntu@2026");
            foreach (var r in roles)
                u.UserRoles.Add(new UserRole { UserId = u.Id, RoleCode = r, ValidFrom = validFrom, ValidTo = validTo });
            return u;
        }

        var now = DateTimeOffset.UtcNow;
        var admin = MakeUser("ADMIN01", "Quản trị viên Phòng HT&CNTT", "admin.htcntt@ntu.edu.vn", htcntt.Id, [SystemRole.INFRA_IT_ADMIN]);
        var rector = MakeUser("HT001", "TS. Quách Hoài Nam (Hiệu trưởng)", "hieutruong@ntu.edu.vn", bgh.Id, [SystemRole.RECTOR]);
        var viceRector = MakeUser("PHT001", "PGS.TS. Phó Hiệu trưởng phụ trách CSVC", "phohieutruong@ntu.edu.vn", bgh.Id, [SystemRole.STAFF]);
        var finance = MakeUser("TC001", "Chuyên viên Kế toán Tài sản", "ketoan.taisan@ntu.edu.vn", ptc.Id, [SystemRole.FINANCE_STAFF]);
        var unitMgr = MakeUser("TDV_CNTT", "Trưởng Khoa Công nghệ thông tin", "truongkhoa.cntt@ntu.edu.vn", kCntt.Id, [SystemRole.UNIT_MANAGER]);
        var staff = MakeUser("GV001", "ThS. Nguyễn Văn An (Giảng viên CNTT)", "an.nv@ntu.edu.vn", kCntt.Id, [SystemRole.STAFF]);
        var labCoord = MakeUser("LAB001", "Giám đốc TT NC&PT Công nghệ cao", "lab.ncptcnc@ntu.edu.vn", ncptcnc.Id, [SystemRole.LAB_COORD, SystemRole.UNIT_MANAGER]);
        var security = MakeUser("BV001", "Cán bộ Kiểm soát An ninh (VP Trường)", "baove.vpt@ntu.edu.vn", vpt.Id, [SystemRole.GATE_SECURITY]);
        var auditor = MakeUser("TT001", "Trưởng Tổ kiểm tra nội bộ 2026", "thanhtra.nd@ntu.edu.vn", bgh.Id, [SystemRole.AUDITOR],
            validFrom: now.AddDays(-7), validTo: now.AddDays(60));
        var ktvCntt = MakeUser("KTV_CNTT", "KS. Trần Minh Khôi (KTV Phòng Lab G8 — Khoa CNTT)", "khoi.tm@ntu.edu.vn", kCntt.Id, [SystemRole.ASSET_TECHNICIAN]);
        var ktvHt = MakeUser("KTV_HT01", "KS. Lê Quốc Bảo (KTV Bảo trì — Phòng HT&CNTT)", "bao.lq@ntu.edu.vn", htcntt.Id, [SystemRole.ASSET_TECHNICIAN]);

        labAi.CustodianUserId = ktvCntt.Id;
        labNet.CustodianUserId = ktvCntt.Id;
        ht1.CustodianUserId = ktvHt.Id;

        db.UsersSet.AddRange(admin, rector, viceRector, finance, unitMgr, staff, labCoord, security, auditor, ktvCntt, ktvHt);

        // 4. Cấu hình hệ thống mặc định (JSONB - thay bảng settings 160+ cột của Snipe-IT)
        db.SystemSettingsSet.AddRange(
            new SystemSetting
            {
                Key = "alert.idle_asset_days",
                GroupName = "SMART_ALERTS",
                ValueJson = JsonDocument.Parse("""{"days": 90, "minUtilizationPercent": 10}"""),
                Description = "ALERT-01 (Điều 9.5 & 15.1.b): Ngưỡng cảnh báo tài sản nhàn rỗi/lãng phí"
            },
            new SystemSetting
            {
                Key = "alert.ineffective_repair_threshold",
                GroupName = "SMART_ALERTS",
                ValueJson = JsonDocument.Parse("""{"maxCostRatioOfOriginal": 0.5, "maxCostRatioOfRemaining": 0.7, "maxTicketsPerYear": 3}"""),
                Description = "ALERT-02 (Điều 28.1.b): Ngưỡng cảnh báo sửa chữa không hiệu quả gợi ý thanh lý"
            },
            new SystemSetting
            {
                Key = "qd686.thresholds",
                GroupName = "REGULATION",
                ValueJson = JsonDocument.Parse("""{"moetDisposalMinVnd": 500000000, "directLeaseMaxDays": 30, "directLeaseMaxVnd": 50000000}"""),
                Description = "Các ngưỡng pháp lý theo QĐ 686/QĐ-ĐHNT ngày 11/05/2026"
            });

        // 5. Audit log khởi tạo hệ thống
        db.AuditLogsSet.Add(new AuditLog
        {
            EntityName = "System",
            EntityId = ntu.Id,
            Action = "SYSTEM_INITIAL_SEED",
            ActorId = admin.Id,
            DocumentRefNo = "686/QĐ-ĐHNT",
            AfterJson = JsonDocument.Parse("""{"units": 11, "locations": 15, "users": 9}"""),
            OccurredAt = now
        });

        await db.SaveChangesAsync(ct);
    }
}
