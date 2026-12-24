using System.Text.Json;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

public class Asset : BaseEntity
{
    public const decimal MoetDisposalThresholdVnd = 500_000_000m;

    public string AssetCode { get; set; } = string.Empty;
    /// <summary>NTU HDSD: Mã lô tài sản (VD: COMP-2022-0022, MVT-2024-0001). Nếu mua đơn lẻ thì bằng AssetCode.</summary>
    public string? BatchCode { get; set; }
    /// <summary>NTU HDSD: Số thứ tự phiên bản trong lô (.01, .02 ... .N).</summary>
    public int InstanceNo { get; set; } = 1;
    /// <summary>NTU HDSD: Tổng số lượng thiết bị trong lô mua sắm gốc.</summary>
    public int BatchTotalQuantity { get; set; } = 1;
    /// <summary>NTU HDSD / qlts.ntu.edu.vn: Mã phiếu nhập / nguồn mua (VD: KHTC).</summary>
    public string? ReceiptVoucherNo { get; set; }
    /// <summary>NTU HDSD / qlts.ntu.edu.vn: Năm mua sắm (VD: 2022, 2024, 2026).</summary>
    public int? PurchaseYear { get; set; }
    public string QrCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid ModelId { get; set; }
    public AssetClass AssetClass { get; set; } = AssetClass.TANGIBLE;

    /// <summary>BR-02: Tài sản mua mới chưa cấp phát phải khởi tạo ở trạng thái IN_STOCK.</summary>
    public AssetStatus Status { get; set; } = AssetStatus.IN_STOCK;
    public FundingSource FundingSource { get; set; } = FundingSource.INVESTMENT_PURCHASE;
    public UsagePurpose UsagePurpose { get; set; } = UsagePurpose.DIRECT_MISSION;

    public Guid ManagingUnitId { get; set; }
    public Guid? HomeLocationId { get; set; }
    public Guid? CurrentLocationId { get; set; }
    public Guid? AssignedUserId { get; set; }
    /// <summary>Option 3: Cán bộ / Kỹ thuật viên trực tiếp vận hành, bảo dưỡng thiết bị (tách bạch với AssignedUserId là người dùng cuối).</summary>
    public Guid? OperatorUserId { get; set; }
    public Guid? QuotaStandardId { get; set; }

    /// <summary>BR-20 (Điều 30.2): Liên kết tài sản bồi thường hiện vật thay thế cho tài sản bị mất.</summary>
    public Guid? ReplacesAssetId { get; set; }

    // Tài chính & Khấu hao (Điều 13.4, 28.1, 33)
    public decimal OriginalCost { get; set; }
    public decimal DepreciationRate { get; set; }
    public decimal AccumulatedDepreciation { get; set; }
    public decimal RemainingValue { get; set; }
    public DateOnly? PutInUseDate { get; set; }

    // Bảo dưỡng & Rủi ro (Điều 4.2, 15.2.d)
    public DateOnly? NextMaintenanceDueDate { get; set; }
    public string? InsurancePolicyNo { get; set; }
    public DateOnly? InsuranceExpiry { get; set; }

    // Cờ kiểm soát tuân thủ QĐ 686
    /// <summary>BR-11 (Điều 8.1): Ẩn tuyệt đối khỏi Cổng Công khai tài sản công.</summary>
    public bool IsStateSecret { get; set; }
    /// <summary>BR-05 (Điều 26.4): Chặn điều chuyển khi đang trong thời hạn cho thuê/liên doanh.</summary>
    public bool IsUnderLeaseOrJv { get; set; }
    /// <summary>Điều 4.3: Tài sản là tài nguyên chỉ kiểm kê hiện vật, không tính khấu hao thông thường.</summary>
    public bool IsPhysicalInventoryOnly { get; set; }
    /// <summary>Điều 33.1.c: Tài sản có hiện vật nhưng chưa hạch toán nguyên giá trên sổ kế toán.</summary>
    public bool IsPendingAccountingValuation { get; set; }

    public JsonDocument CustomSpecsJson { get; set; } = JsonDocument.Parse("{}");

    public AssetModel Model { get; set; } = null!;
    public OrganizationUnit ManagingUnit { get; set; } = null!;
    public Location? HomeLocation { get; set; }
    public Location? CurrentLocation { get; set; }
    public User? AssignedUser { get; set; }
    public User? OperatorUser { get; set; }
    public QuotaStandard? QuotaStandard { get; set; }
    public Asset? ReplacesAsset { get; set; }

    public ICollection<AssetDocument> Documents { get; set; } = [];
    public ICollection<AssetRevaluation> Revaluations { get; set; } = [];

    /// <summary>BR-05 (Điều 26.4): Chặn tuyệt đối điều chuyển tài sản đang cho thuê / liên doanh liên kết.</summary>
    public void EnsureTransferable()
    {
        if (IsUnderLeaseOrJv || Status == AssetStatus.LEASED_OR_JV)
            throw new DomainException(
                "BR_05_ASSET_UNDER_LEASE",
                "Không được phép điều chuyển tài sản công đang trong thời hạn cho thuê, liên doanh, liên kết (Điều 26.4 QĐ 686/QĐ-ĐHNT).",
                422);

        if (Status != AssetStatus.IN_USE && Status != AssetStatus.RECLAIMED)
            throw new DomainException(
                "ASSET_NOT_TRANSFERABLE_STATUS",
                $"Chỉ được điều chuyển tài sản đang ở trạng thái IN_USE hoặc RECLAIMED (hiện tại: {Status}).",
                422);
    }

    /// <summary>BR-07 (Điều 25.2): Cấm tháo dỡ bộ phận/linh kiện khi tài sản đã có Quyết định thu hồi.</summary>
    public void EnsureComponentModificationAllowed()
    {
        if (Status == AssetStatus.RECLAIMED)
            throw new DomainException(
                "BR_07_RECLAIMED_LOCKED",
                "Nghiêm cấm tháo dỡ, thay đổi bộ phận của tài sản đã có Quyết định thu hồi (Điều 25.2 QĐ 686/QĐ-ĐHNT).",
                422);
    }

    /// <summary>BR-06 (Điều 28.3): Phân cấp thẩm quyền thanh lý ngưỡng 500 triệu VNĐ.</summary>
    public bool RequiresMoetApprovalForDisposal(bool isBuildingOrFacility) =>
        isBuildingOrFacility && OriginalCost >= MoetDisposalThresholdVnd;

    /// <summary>BR-15 (Điều 33): Cập nhật nguyên giá duy nhất thông qua nghiệp vụ Đánh giá lại.</summary>
    public void ApplyRevaluation(decimal newOriginalCost)
    {
        if (newOriginalCost < 0)
            throw new DomainException("INVALID_COST", "Nguyên giá đánh giá lại không được âm.", 400);

        OriginalCost = newOriginalCost;
        RemainingValue = Math.Max(0, OriginalCost - AccumulatedDepreciation);
        IsPendingAccountingValuation = false;
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>Điều 13.4 QĐ 686: Tính hao mòn/khấu hao định kỳ; bỏ qua tài sản hiện vật/tài nguyên & chờ định giá.</summary>
    public decimal ApplyPeriodicDepreciation(int months)
    {
        if (months <= 0 || IsPhysicalInventoryOnly || IsPendingAccountingValuation || DepreciationRate <= 0 || RemainingValue <= 0)
            return 0m;

        if (Status is not (AssetStatus.IN_USE or AssetStatus.LEASED_OR_JV or AssetStatus.UNDER_MAINTENANCE))
            return 0m;

        var periodDep = Math.Round(OriginalCost * (DepreciationRate / 100m) * (months / 12m), 0, MidpointRounding.AwayFromZero);
        if (periodDep <= 0) return 0m;

        var applied = Math.Min(periodDep, RemainingValue);
        AccumulatedDepreciation += applied;
        RemainingValue -= applied;
        UpdatedAt = DateTimeOffset.UtcNow;
        return applied;
    }
}
