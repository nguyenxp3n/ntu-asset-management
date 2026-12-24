using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

/// <summary>
/// Phase 5: Dashboard phân tích điều hành, 4 Cảnh báo Thông minh (ALERT-01..04),
/// Báo cáo biến động Hằng Quý (Điều 13.5) & Chạy khấu hao định kỳ (Điều 13.4 QĐ 686/QĐ-ĐHNT).
/// </summary>
public class DashboardService(IAppDbContext db, IAuditLogService audit)
{
    private static readonly SemaphoreSlim DepreciationLock = new(1, 1);

    public async Task<DashboardOverviewDto> GetOverviewAsync(int year, int? quarter, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        if (quarter.HasValue && (quarter.Value < 1 || quarter.Value > 4))
            throw new DomainException("INVALID_QUARTER", "Quý báo cáo phải nằm trong khoảng từ 1 đến 4.", 400);

        var assetsQuery = db.Assets
            .Include(a => a.ManagingUnit)
            .Include(a => a.Model).ThenInclude(m => m.Category)
            .Include(a => a.OperatorUser)
            .Include(a => a.CurrentLocation).ThenInclude(l => l!.CustodianUser)
            .AsQueryable();
        if (!canSeeStateSecret)
            assetsQuery = assetsQuery.Where(a => !a.IsStateSecret);
        var assets = await assetsQuery.ToListAsync(ct);

        var units = await db.OrganizationUnits.ToListAsync(ct);
        var totalLocations = await db.Locations.CountAsync(ct);
        var totalUsers = await db.Users.CountAsync(ct);

        var transfers = await db.TransferRequests.ToListAsync(ct);
        var disposals = await db.DisposalRequests.ToListAsync(ct);
        var tickets = await db.MaintenanceTickets.ToListAsync(ct);
        var contracts = await db.ExploitationContracts.ToListAsync(ct);

        var byUnit = assets
            .GroupBy(a => new { a.ManagingUnit.Code, a.ManagingUnit.Name })
            .Select(g => new BreakdownItemDto(
                g.Key.Code,
                g.Key.Name,
                g.Count(),
                g.Sum(x => x.OriginalCost),
                g.Sum(x => x.RemainingValue)))
            .OrderByDescending(x => x.OriginalCost)
            .ToList();

        var byStatus = assets
            .GroupBy(a => a.Status)
            .Select(g => new BreakdownItemDto(
                g.Key.ToString(),
                g.Key.ToString(),
                g.Count(),
                g.Sum(x => x.OriginalCost),
                g.Sum(x => x.RemainingValue)))
            .OrderByDescending(x => x.Count)
            .ToList();

        var byAssetClass = assets
            .GroupBy(a => a.AssetClass)
            .Select(g => new BreakdownItemDto(
                g.Key.ToString(),
                g.Key.ToString(),
                g.Count(),
                g.Sum(x => x.OriginalCost),
                g.Sum(x => x.RemainingValue)))
            .OrderByDescending(x => x.OriginalCost)
            .ToList();

        var byFunding = assets
            .GroupBy(a => a.FundingSource)
            .Select(g => new BreakdownItemDto(
                g.Key.ToString(),
                g.Key.ToString(),
                g.Count(),
                g.Sum(x => x.OriginalCost),
                g.Sum(x => x.RemainingValue)))
            .OrderByDescending(x => x.OriginalCost)
            .ToList();

        var quarterlyVariations = new List<QuarterlyVariationDto>(4);
        for (var q = 1; q <= 4; q++)
        {
            var qStartMonth = (q - 1) * 3 + 1;
            var qEndMonth = q * 3;

            bool InQuarter(DateTimeOffset dt) => dt.Year == year && dt.Month >= qStartMonth && dt.Month <= qEndMonth;
            bool DateInQuarter(DateOnly d) => d.Year == year && d.Month >= qStartMonth && d.Month <= qEndMonth;

            var qNewAssets = assets.Where(a =>
                (a.PutInUseDate.HasValue && DateInQuarter(a.PutInUseDate.Value)) ||
                (!a.PutInUseDate.HasValue && InQuarter(a.CreatedAt))).ToList();

            var qTransfers = transfers.Where(t =>
                t.Status == WorkflowStatus.COMPLETED && t.CompletedAt.HasValue && InQuarter(t.CompletedAt.Value)).ToList();

            var qDisposals = disposals.Where(d =>
                d.Status == WorkflowStatus.COMPLETED && d.CompletedAt.HasValue && InQuarter(d.CompletedAt.Value)).ToList();

            var qMaint = tickets.Where(m => InQuarter(m.CreatedAt)).ToList();

            var qContracts = contracts.Where(c => DateInQuarter(c.StartDate)).ToList();

            quarterlyVariations.Add(new QuarterlyVariationDto(
                q,
                $"Quý {q}/{year}",
                qNewAssets.Count,
                qNewAssets.Sum(a => a.OriginalCost),
                qTransfers.Count,
                qDisposals.Count,
                qDisposals.Sum(d => d.ProceedsAmount),
                qMaint.Count,
                qMaint.Sum(m => m.ActualCost),
                qContracts.Count,
                qContracts.Sum(c => c.NetRevenue())));
        }

        return new DashboardOverviewDto(
            year,
            quarter,
            assets.Count,
            assets.Count(a => a.Status == AssetStatus.IN_USE),
            assets.Count(a => a.Status == AssetStatus.IN_STOCK),
            assets.Count(a => a.Status == AssetStatus.UNDER_MAINTENANCE),
            assets.Count(a => a.Status == AssetStatus.LEASED_OR_JV || a.IsUnderLeaseOrJv),
            assets.Count(a => a.Status is AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF),
            assets.Count(a => a.IsPendingAccountingValuation),
            assets.Count(a => a.IsStateSecret),
            units.Count,
            units.Count(u => u.IsIndependentAccounting),
            totalLocations,
            totalUsers,
            assets.Sum(a => a.OriginalCost),
            assets.Sum(a => a.AccumulatedDepreciation),
            assets.Sum(a => a.RemainingValue),
            tickets.Sum(m => m.ActualCost),
            contracts.Sum(c => c.NetRevenue()),
            byUnit,
            byStatus,
            byAssetClass,
            byFunding,
            quarterlyVariations);
    }

    /// <summary>
    /// 4 Cảnh báo Thông minh chuẩn QĐ 686/QĐ-ĐHNT (ALERT-01 -> ALERT-04).
    /// </summary>
    public async Task<SmartAlertsResponse> GetSmartAlertsAsync(bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var now = DateTimeOffset.UtcNow;
        var alerts = new List<SmartAlertItemDto>();

        var assetsQuery = db.Assets
            .Include(a => a.ManagingUnit)
            .Include(a => a.Model).ThenInclude(m => m.Category)
            .Include(a => a.OperatorUser)
            .Include(a => a.CurrentLocation).ThenInclude(l => l!.CustodianUser)
            .AsQueryable();
        if (!canSeeStateSecret)
            assetsQuery = assetsQuery.Where(a => !a.IsStateSecret);
        var assets = await assetsQuery.ToListAsync(ct);

        var usageLogs = await db.AssetUsageLogs.ToListAsync(ct);
        var tickets = await db.MaintenanceTickets.ToListAsync(ct);
        var contractsQuery = db.ExploitationContracts.Include(c => c.Asset).ThenInclude(a => a.ManagingUnit).AsQueryable();
        if (!canSeeStateSecret)
            contractsQuery = contractsQuery.Where(c => !c.Asset.IsStateSecret);
        var contracts = await contractsQuery.ToListAsync(ct);
        var consumables = await db.ConsumableBatches.Include(c => c.Unit).ToListAsync(ct);
        var licenses = await db.SoftwareLicenses.Include(l => l.ManagingUnit).ToListAsync(ct);

        // ALERT-01: Tài sản IN_USE nhàn rỗi > 90 ngày không ghi nhận Nhật ký sử dụng (Điều 15.1.b -> gợi ý WF-04B / WF-05)
        var idleCutoff = today.AddDays(-90);
        var latestUsageByAsset = usageLogs
            .GroupBy(u => u.AssetId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.UsageDate));

        foreach (var a in assets.Where(x =>
            x.Status == AssetStatus.IN_USE &&
            !x.IsPhysicalInventoryOnly &&
            !x.Model.Category.IsBuildingOrFacility))
        {
            var hasRecentUsage = latestUsageByAsset.TryGetValue(a.Id, out var lastDate) && lastDate >= idleCutoff;
            var referenceStart = a.PutInUseDate ?? DateOnly.FromDateTime(a.CreatedAt.UtcDateTime);
            var oldEnoughToCheck = referenceStart <= idleCutoff;

            if (!hasRecentUsage && oldEnoughToCheck)
            {
                var detailText = latestUsageByAsset.TryGetValue(a.Id, out var prev)
                    ? $"Lần sử dụng gần nhất: {prev:dd/MM/yyyy} (quá 90 ngày không phát sinh lượt dùng)."
                    : "Chưa ghi nhận Nhật ký sử dụng nào từ khi đưa vào khai thác.";

                alerts.Add(new SmartAlertItemDto(
                    "ALERT-01",
                    "MEDIUM",
                    "Tài sản có dấu hiệu nhàn rỗi / sử dụng dưới công suất (Điều 15.1.b)",
                    detailText,
                    "Rà soát điều chuyển từ nơi thừa sang nơi thiếu (WF-04B) hoặc thu hồi về Trường (WF-05).",
                    "/transfers",
                    a.AssetCode,
                    a.Name,
                    a.ManagingUnit.Name,
                    null));
            }
        }

        // ALERT-02: Chi phí sửa chữa không hiệu quả (> 50% nguyên giá hoặc > 70% giá trị còn lại hoặc >= 3 lần/12 tháng) -> WF-06
        var twelveMonthsAgo = now.AddMonths(-12);
        var ticketsByAsset = tickets.GroupBy(t => t.AssetId).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var a in assets.Where(x => x.Status is not (AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)))
        {
            if (!ticketsByAsset.TryGetValue(a.Id, out var assetTickets) || assetTickets.Count == 0) continue;

            var totalRepairCost = assetTickets.Sum(t => t.ActualCost);
            var recentCount = assetTickets.Count(t => t.CreatedAt >= twelveMonthsAgo);
            var overHalfOriginal = a.OriginalCost > 0 && totalRepairCost > a.OriginalCost * 0.5m;
            var overSeventyRemaining = a.RemainingValue > 0 && totalRepairCost > a.RemainingValue * 0.7m;
            var frequentBreakdowns = recentCount >= 3;

            if (overHalfOriginal || overSeventyRemaining || frequentBreakdowns)
            {
                alerts.Add(new SmartAlertItemDto(
                    "ALERT-02",
                    "HIGH",
                    "Sửa chữa không hiệu quả — Gợi ý Thanh lý (Điều 28.1 QĐ 686)",
                    $"Tổng chi phí sửa chữa lũy kế {totalRepairCost:N0} ₫ ({recentCount} lần/12 tháng) so với nguyên giá {a.OriginalCost:N0} ₫.",
                    "Đánh giá tình trạng kỹ thuật và lập hồ sơ Thanh lý / Phá dỡ (WF-06).",
                    "/disposals",
                    a.AssetCode,
                    a.Name,
                    a.ManagingUnit.Name,
                    null));
            }
        }

        // ALERT-03: Sắp đến hạn bảo dưỡng định kỳ NSX / kiểm định PCCC (<= 15 ngày hoặc quá hạn)
        var maintHorizon = today.AddDays(15);
        foreach (var a in assets.Where(x =>
            x.NextMaintenanceDueDate.HasValue &&
            x.NextMaintenanceDueDate.Value <= maintHorizon &&
            x.Status is AssetStatus.IN_USE or AssetStatus.LEASED_OR_JV))
        {
            var due = a.NextMaintenanceDueDate!.Value;
            var overdue = due < today;
            var custodianName = a.OperatorUser?.FullName ?? a.CurrentLocation?.CustodianUser?.FullName;
            var custodianNote = string.IsNullOrWhiteSpace(custodianName) ? "" : $" Phụ trách kỹ thuật: {custodianName}.";
            alerts.Add(new SmartAlertItemDto(
                "ALERT-03",
                overdue ? "HIGH" : "MEDIUM",
                overdue ? "Quá hạn bảo dưỡng định kỳ / kiểm định PCCC" : "Sắp đến hạn bảo dưỡng định kỳ (<= 15 ngày)",
                (overdue
                    ? $"Đã quá hạn lịch bảo dưỡng từ ngày {due:dd/MM/yyyy}."
                    : $"Đến hạn bảo dưỡng vào ngày {due:dd/MM/yyyy} (còn {due.DayNumber - today.DayNumber} ngày).") + custodianNote,
                "Lập phiếu bảo dưỡng định kỳ (01/BTBDSC) hoặc kiểm định an toàn PCCC.",
                "/maintenance",
                a.AssetCode,
                a.Name,
                a.ManagingUnit.Name,
                due));
        }

        // ALERT-04: Sắp hết hạn (<= 30 ngày) hoặc đã hết hạn: Hợp đồng cho thuê, Bảo hiểm TS, Vật tiêu hao, Bản quyền PM
        var expiryHorizon = today.AddDays(30);

        foreach (var c in contracts.Where(x => x.EndDate <= expiryHorizon && x.Status != WorkflowStatus.COMPLETED && x.Status != WorkflowStatus.CANCELLED))
        {
            var expired = c.EndDate < today;
            alerts.Add(new SmartAlertItemDto(
                "ALERT-04",
                expired ? "HIGH" : "MEDIUM",
                expired ? "Hợp đồng cho thuê / khai thác đã hết hạn" : "Hợp đồng cho thuê / khai thác sắp hết hạn (<= 30 ngày)",
                $"Hợp đồng {c.ContractNo} với {c.PartnerName} kết thúc ngày {c.EndDate:dd/MM/yyyy}.",
                "Thực hiện thanh lý hợp đồng, kiểm kê phần đầu tư thêm của bên thuê (Điều 24.4) hoặc gia hạn đúng ngưỡng BR-10.",
                "/operations",
                c.ContractNo,
                $"{c.Asset.AssetCode} — {c.PartnerName}",
                c.Asset.ManagingUnit.Name,
                c.EndDate));
        }

        foreach (var a in assets.Where(x =>
            x.InsuranceExpiry.HasValue &&
            x.InsuranceExpiry.Value <= expiryHorizon &&
            x.Status is not (AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)))
        {
            var due = a.InsuranceExpiry!.Value;
            alerts.Add(new SmartAlertItemDto(
                "ALERT-04",
                due < today ? "HIGH" : "LOW",
                due < today ? "Bảo hiểm tài sản đã hết hiệu lực" : "Bảo hiểm tài sản sắp hết hạn (<= 30 ngày)",
                $"Hợp đồng bảo hiểm {a.InsurancePolicyNo ?? "(chưa ghi số)"} hết hạn ngày {due:dd/MM/yyyy}.",
                "Gia hạn hợp đồng bảo hiểm rủi ro tài sản công (Điều 4.2 QĐ 686).",
                "/assets",
                a.AssetCode,
                a.Name,
                a.ManagingUnit.Name,
                due));
        }

        foreach (var b in consumables.Where(x => x.ExpiryDate.HasValue && x.QuantityOnHand > 0 && x.ExpiryDate.Value <= expiryHorizon))
        {
            var due = b.ExpiryDate!.Value;
            alerts.Add(new SmartAlertItemDto(
                "ALERT-04",
                due < today ? "HIGH" : "MEDIUM",
                due < today ? "Vật tiêu hao đã hết hạn sử dụng (BR-09)" : "Vật tiêu hao sắp hết hạn (<= 30 ngày)",
                $"Lô {b.BatchCode} còn tồn {b.QuantityOnHand} {b.MeasureUnit}, hạn dùng {due:dd/MM/yyyy}.",
                due < today
                    ? "Lập biên bản Hủy bỏ có xác nhận của Phòng Tài chính theo Điều 18.3 QĐ 686."
                    : "Ưu tiên xuất dùng hoặc kiểm tra chất lượng trước ngày hết hạn.",
                "/inventory?tab=consumables",
                b.BatchCode,
                b.Name,
                b.Unit.Name,
                due));
        }

        foreach (var l in licenses.Where(x => x.ExpiryDate.HasValue && x.ExpiryDate.Value <= expiryHorizon))
        {
            var due = l.ExpiryDate!.Value;
            alerts.Add(new SmartAlertItemDto(
                "ALERT-04",
                due < today ? "HIGH" : "MEDIUM",
                due < today ? "Bản quyền phần mềm đã hết hạn" : "Bản quyền phần mềm sắp hết hạn (<= 30 ngày)",
                $"Phần mềm {l.Name} ({l.Vendor}) hết hạn ngày {due:dd/MM/yyyy}.",
                "Lập dự trù gia hạn bản quyền vào Kế hoạch mua sắm (WF-01).",
                "/inventory?tab=licenses",
                l.Code,
                l.Name,
                l.ManagingUnit.Name,
                due));
        }

        var ordered = alerts
            .OrderBy(a => a.Severity == "HIGH" ? 0 : a.Severity == "MEDIUM" ? 1 : 2)
            .ThenBy(a => a.AlertCode)
            .ToList();

        return new SmartAlertsResponse(
            ordered.Count,
            ordered.Count(a => a.AlertCode == "ALERT-01"),
            ordered.Count(a => a.AlertCode == "ALERT-02"),
            ordered.Count(a => a.AlertCode == "ALERT-03"),
            ordered.Count(a => a.AlertCode == "ALERT-04"),
            ordered);
    }

    /// <summary>
    /// Điều 13.4 QĐ 686: Chạy trích hao mòn / khấu hao tài sản công định kỳ (bỏ qua tài nguyên hiện vật & tài sản chờ định giá).
    /// </summary>
    public async Task<RunDepreciationResult> RunPeriodicDepreciationAsync(
        Guid actorId, RunDepreciationRequest req, CancellationToken ct = default)
    {
        if (req.Months is < 1 or > 12)
            throw new DomainException("INVALID_DEPRECIATION_MONTHS", "Số tháng trích khấu hao mỗi kỳ phải từ 1 đến 12 tháng.", 400);

        if (string.IsNullOrWhiteSpace(req.PeriodLabel))
            throw new DomainException("DEPRECIATION_PERIOD_REQUIRED", "Tên kỳ khấu hao là bắt buộc.", 400);

        var periodLabel = req.PeriodLabel.Trim();

        await DepreciationLock.WaitAsync(ct);
        try
        {
            var existingLabels = await db.AuditLogs
                .Where(l => l.Action == "RUN_PERIODIC_DEPRECIATION"
                            && l.DocumentRefNo != null
                            && l.DocumentRefNo.Length == periodLabel.Length)
                .Select(l => l.DocumentRefNo!)
                .ToListAsync(ct);
            if (existingLabels.Any(l => string.Equals(l, periodLabel, StringComparison.OrdinalIgnoreCase)))
                throw new DomainException("DEPRECIATION_PERIOD_EXISTS", $"Kỳ khấu hao '{periodLabel}' đã được trích trước đó.", 409);

            var assets = await db.Assets.ToListAsync(ct);
            var processed = 0;
            var skipped = 0;
            var totalDep = 0m;

            await db.ExecuteInTransactionAsync(async token =>
            {
                foreach (var asset in assets)
                {
                    var applied = asset.ApplyPeriodicDepreciation(req.Months);
                    if (applied > 0)
                    {
                        processed++;
                        totalDep += applied;
                    }
                    else
                    {
                        skipped++;
                    }
                }

                audit.StageLog("System", Guid.Empty, "RUN_PERIODIC_DEPRECIATION", actorId,
                    after: new { periodLabel, req.Months, ProcessedAssetsCount = processed, SkippedAssetsCount = skipped, TotalDepreciatedAmount = totalDep },
                    documentRefNo: periodLabel);

                await db.SaveChangesAsync(token);
            }, ct);

            return new RunDepreciationResult(periodLabel, req.Months, processed, skipped, totalDep, DateTimeOffset.UtcNow);
        }
        finally
        {
            DepreciationLock.Release();
        }
    }
}
