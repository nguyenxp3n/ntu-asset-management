using Microsoft.EntityFrameworkCore;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Infrastructure.Persistence;

public static class NtuSeedPhase4Data
{
    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        if (await db.RegulationDocumentsSet.AnyAsync(ct))
            return;

        var admin = await db.UsersSet.FirstAsync(u => u.EmployeeCode == "ADMIN01", ct);
        var staff = await db.UsersSet.FirstAsync(u => u.EmployeeCode == "GV001", ct);
        var ktvHt = await db.UsersSet.FirstOrDefaultAsync(u => u.EmployeeCode == "KTV_HT01", ct);
        var leasedAsset = await db.AssetsSet.FirstOrDefaultAsync(a => a.AssetCode == "NTU-AUX-2024-001", ct);
        var labAsset = await db.AssetsSet.FirstOrDefaultAsync(a => a.AssetCode == "NTU-LAB-2023-005", ct);
        var pcAsset = await db.AssetsSet.FirstOrDefaultAsync(a => a.AssetCode == "NTU-IT-2024-010", ct);

        // 1. Thư viện Văn bản quy chế (Điều 8.3.a, Điều 12.9)
        db.RegulationDocumentsSet.AddRange(
            new RegulationDocument
            {
                DocNumber = "686/QĐ-ĐHNT",
                Title = "Quy chế Quản lý, sử dụng tài sản công của Trường Đại học Nha Trang",
                Category = "REGULATION",
                IssuedDate = new DateOnly(2026, 5, 11),
                Summary = "Thay thế các QĐ 1268/2021, 1339/2023, 1472/2023; quy định phân cấp, điều chuyển, bảo trì, kiểm kê 01/01, thanh lý và công khai 01-04/CKTS.",
                FileUrl = "/docs/qd-686-quy-che-qlsd-tai-san-cong-cua-truong-dhnt-pdf.pdf"
            },
            new RegulationDocument
            {
                DocNumber = "15/2025/QĐ-TTg",
                Title = "Quy định tiêu chuẩn, định mức, chế độ quản lý, sử dụng máy móc, thiết bị",
                Category = "QUOTA",
                IssuedDate = new DateOnly(2025, 6, 14),
                Summary = "Căn cứ định mức máy móc thiết bị dùng chung và chuyên dùng trong lĩnh vực giáo dục đại học."
            },
            new RegulationDocument
            {
                DocNumber = "120/2025/TT-BTC",
                Title = "Thông tư hướng dẫn Nghị định 186/2025/NĐ-CP về quản lý, sử dụng tài sản công",
                Category = "FORM_GUIDE",
                IssuedDate = new DateOnly(2025, 12, 18),
                Summary = "Hướng dẫn chi tiết sổ sách kế toán, khấu hao và các biểu mẫu công khai tài sản công."
            });

        // 2. Hợp đồng khai thác mẫu cho Mặt bằng Căn-tin G1 (đổ số liệu vào 04/CKTS)
        if (leasedAsset is not null)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            db.ExploitationContractsSet.Add(new ExploitationContract
            {
                ProposalNo = "DA-KT-2025-01",
                ContractNo = "HD-CT-G1-2025",
                AssetId = leasedAsset.Id,
                PartnerName = "Công ty TNHH Dịch vụ Ẩm thực Nha Trang",
                LeaseMethod = LeaseMethod.AUCTION,
                StartDate = today.AddMonths(-11),
                EndDate = today.AddDays(20), // Sắp hết hạn <= 30 ngày -> kích hoạt ALERT-04!
                ContractValue = 180_000_000m,
                CostDepreciation = 16_800_000m,
                CostValuationAuction = 5_000_000m,
                CostManagement = 12_000_000m,
                CostOther = 3_200_000m,
                HasThreeRequiredDocs = true,
                Status = WorkflowStatus.APPROVED
            });
        }

        // 3. Nhật ký sử dụng & Phiếu sửa chữa mẫu (để có dữ liệu sống cho Phase 4 & Dashboard Phase 5)
        if (pcAsset is not null)
        {
            db.AssetUsageLogsSet.Add(new AssetUsageLog
            {
                AssetId = pcAsset.Id,
                LoggedById = staff.Id,
                UsageDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-3),
                HoursUsed = 6.5m,
                SessionCount = 2,
                Note = "Thực hành môn Học máy & AI lớp 65.CNTT"
            });

            db.MaintenanceTicketsSet.Add(new MaintenanceTicket
            {
                FormCode = "01/BTBDSC-2026-001",
                AssetId = pcAsset.Id,
                ReportedById = staff.Id,
                MaintenanceType = MaintenanceType.REPAIR_01_BTBDSC,
                IssueDescription = "Nguồn máy trạm bị sụt áp, quạt tản nhiệt kêu to cần thay mới.",
                ResolutionNote = "Đã thay bộ nguồn 850W và vệ sinh toàn bộ hệ thống tản nhiệt.",
                ActualCost = 3_200_000m,
                IsRecoveryInitiative = true,
                Status = WorkflowStatus.COMPLETED,
                HandledByHtId = admin.Id,
                AssignedTechnicianId = ktvHt?.Id,
                TechnicianReportNote = "Đã kiểm tra đo áp nguồn, thay mới PSU 850W và vệ sinh tản nhiệt, máy vận hành ổn định.",
                TechnicianSubmittedAt = DateTimeOffset.UtcNow.AddDays(-11),
                CompletedAt = DateTimeOffset.UtcNow.AddDays(-10)
            });
        }

        if (labAsset is not null)
        {
            // Không ghi usage log gần đây -> sang Phase 5 sẽ kích hoạt ALERT-01 (nhàn rỗi > 90 ngày)!
            db.AssetUsageLogsSet.Add(new AssetUsageLog
            {
                AssetId = labAsset.Id,
                LoggedById = admin.Id,
                UsageDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-120),
                HoursUsed = 4.0m,
                SessionCount = 1,
                Note = "Đợt thí nghiệm kiểm thử mẫu thủy sản Q2"
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
