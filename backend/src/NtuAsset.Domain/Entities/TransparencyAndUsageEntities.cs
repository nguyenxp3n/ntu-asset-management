using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// WF-09 (Điều 15.1.b): Nhật ký tần suất sử dụng thiết bị (đầu vào cho cảnh báo lãng phí ALERT-01).
/// </summary>
public class AssetUsageLog : BaseEntity
{
    public Guid AssetId { get; set; }
    public Guid LoggedById { get; set; }
    public DateOnly UsageDate { get; set; }
    public decimal HoursUsed { get; set; }
    public int SessionCount { get; set; } = 1;
    public string? Note { get; set; }

    public Asset Asset { get; set; } = null!;
    public User LoggedBy { get; set; } = null!;
}

/// <summary>
/// WF-09 (Điều 14.2): Sổ kiểm soát tài sản công mang ra / vào cổng Trường (Văn phòng Trường).
/// </summary>
public class GatePassLog : BaseEntity
{
    public Guid AssetId { get; set; }
    public Guid CarrierUserId { get; set; }
    public Guid SecurityUserId { get; set; }
    public string Purpose { get; set; } = string.Empty;
    public DateTimeOffset CheckedOutAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReturnedAt { get; set; }

    public Asset Asset { get; set; } = null!;
    public User CarrierUser { get; set; } = null!;
    public User SecurityUser { get; set; } = null!;
}

/// <summary>
/// Điều 20-24 QĐ 686: Hồ sơ Đề án & Hợp đồng khai thác, cho thuê, liên doanh liên kết.
/// Thực thi BR-05, BR-10, BR-12, BR-18 và đổ số liệu vào 04/CKTS.
/// </summary>
public class ExploitationContract : BaseEntity
{
    public const int DirectLeaseMaxDays = 30;
    public const decimal DirectLeaseMaxVnd = 50_000_000m;

    public string ProposalNo { get; set; } = string.Empty;
    public string ContractNo { get; set; } = string.Empty;
    public Guid AssetId { get; set; }
    public Guid? ParentProposalId { get; set; } // BR-18 (Điều 22.2): Đề án bổ sung nếu phát sinh tài sản mới
    public string PartnerName { get; set; } = string.Empty;
    public LeaseMethod LeaseMethod { get; set; } = LeaseMethod.AUCTION;
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal ContractValue { get; set; }

    /// <summary>Điều 20.2.d & 24.5: Phần giá trị bên thuê đầu tư thêm thuộc về Nhà trường khi hết hạn.</summary>
    public decimal LesseeAddedInvestmentValue { get; set; }

    // 4 khoản chi phí hợp lý khi cho thuê (Điều 24.6) -> tính doanh thu thuần 04/CKTS
    public decimal CostDepreciation { get; set; }
    public decimal CostValuationAuction { get; set; }
    public decimal CostManagement { get; set; }
    public decimal CostOther { get; set; }

    /// <summary>BR-18 (Điều 22.1): Bắt buộc đủ 3 hồ sơ (Văn bản đề nghị + Đề án + Hồ sơ liên quan).</summary>
    public bool HasThreeRequiredDocs { get; set; }
    public WorkflowStatus Status { get; set; } = WorkflowStatus.APPROVED;

    public Asset Asset { get; set; } = null!;

    public decimal TotalOperatingCosts() => CostDepreciation + CostValuationAuction + CostManagement + CostOther;
    public decimal NetRevenue() => ContractValue - TotalOperatingCosts();

    /// <summary>BR-10 (Điều 24.5): Gia hạn hợp đồng < 5 năm không vượt thời hạn lần đầu & giá không thấp hơn lần trước.</summary>
    public void ValidateExtension(DateOnly newEndDate, decimal newContractValue)
    {
        var initialDays = EndDate.DayNumber - StartDate.DayNumber;
        if (initialDays >= 365 * 5)
            throw new DomainException("BR_10_INITIAL_OVER_5Y", "Chỉ áp dụng gia hạn theo Điều 24.5 cho hợp đồng lần đầu dưới 05 năm.", 422);

        var extDays = newEndDate.DayNumber - EndDate.DayNumber;
        if (extDays <= 0 || extDays > initialDays)
            throw new DomainException("BR_10_EXT_DURATION_EXCEEDED",
                $"Thời gian gia hạn ({extDays} ngày) không được vượt quá thời hạn cho thuê lần đầu ({initialDays} ngày) theo Điều 24.5.", 422);

        if (newContractValue < ContractValue)
            throw new DomainException("BR_10_EXT_PRICE_LOWER",
                "Giá cho thuê gia hạn không được thấp hơn giá cho thuê của lần trước (Điều 24.5 QĐ 686).", 422);
    }
}

/// <summary>
/// Điều 8.3.a & Điều 12.9: Thư viện Văn bản, Nội quy, Định mức tài sản công NTU.
/// </summary>
public class RegulationDocument : BaseEntity
{
    public string DocNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Category { get; set; } = "REGULATION"; // REGULATION, QUOTA, FORM_GUIDE
    public DateOnly IssuedDate { get; set; }
    public string Summary { get; set; } = string.Empty;
    public string? FileUrl { get; set; }
}

/// <summary>
/// Điều 8.3.a, 15.2.c, 37.5: Hộp thư Ý kiến Giám sát & Phản ánh vướng mắc của VC, NLĐ.
/// </summary>
public class FeedbackSuggestion : BaseEntity
{
    public Guid SubmittedById { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string Status { get; set; } = "RECEIVED"; // RECEIVED, REVIEWING, RESPONDED
    public string? ResponseNote { get; set; }
    public DateTimeOffset? RespondedAt { get; set; }

    public User SubmittedBy { get; set; } = null!;
}
