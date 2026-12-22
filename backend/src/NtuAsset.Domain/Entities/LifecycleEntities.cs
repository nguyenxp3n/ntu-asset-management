using System.Text.Json;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// WF-01 (Điều 11.1.c, 15.1.a, 17.3): Kế hoạch đầu tư mua sắm / bảo trì hằng năm.
/// </summary>
public class ProcurementPlan : BaseEntity
{
    public string PlanCode { get; set; } = string.Empty;
    public int FiscalYear { get; set; }
    public Guid UnitId { get; set; }
    public BudgetSource BudgetSource { get; set; } = BudgetSource.STATE_BUDGET;
    public string Title { get; set; } = string.Empty;
    public decimal TotalEstimatedCost { get; set; }
    public bool ExceedsQuotaWarning { get; set; }
    public string? QuotaJustification { get; set; }
    public WorkflowStatus Status { get; set; } = WorkflowStatus.PENDING_REVIEW;
    public JsonDocument LineItemsJson { get; set; } = JsonDocument.Parse("[]");

    public Guid CreatedById { get; set; }
    public Guid? ReviewedByHtId { get; set; }
    public Guid? BudgetedByFinanceId { get; set; }
    public Guid? ApprovedByRectorId { get; set; }
    public Guid? ActedAsDelegateForId { get; set; }

    public OrganizationUnit Unit { get; set; } = null!;
    public User CreatedBy { get; set; } = null!;
}

/// <summary>
/// WF-04A/B (Điều 16.2 & Điều 26): Phiếu điều chuyển nội bộ / liên đơn vị.
/// Khóa cứng PaymentAmount = 0 theo Điều 26.4 (BR-05).
/// </summary>
public class TransferRequest : BaseEntity
{
    public string RequestNo { get; set; } = string.Empty;
    public Guid AssetId { get; set; }
    public TransferScope Scope { get; set; }
    public Guid FromUnitId { get; set; }
    public Guid ToUnitId { get; set; }
    public Guid? FromLocationId { get; set; }
    public Guid? ToLocationId { get; set; }
    public Guid? ToAssignedUserId { get; set; }
    public string Reason { get; set; } = string.Empty;

    /// <summary>Điều 26.4: Không thực hiện thanh toán giá trị tài sản khi điều chuyển.</summary>
    public decimal PaymentAmount { get; set; } = 0m;
    public WorkflowStatus Status { get; set; } = WorkflowStatus.PENDING_APPROVAL;

    /// <summary>NTU HDSD: Ngày biên bản điều chuyển / gán nhân sự.</summary>
    public DateOnly? MinuteDate { get; set; }
    /// <summary>NTU HDSD mục 6: true = Gán nhân sự sử dụng tài sản; false = Điều chuyển nội bộ/liên ĐV.</summary>
    public bool IsUserAssignment { get; set; }
    /// <summary>NTU HDSD / qlts.ntu.edu.vn: Khóa cập nhật biên bản sau khi hoàn tất/chốt ký.</summary>
    public bool IsLocked { get; set; }
    /// <summary>NTU HDSD: File biên bản đã ký đính kèm (upload/download).</summary>
    public string? SignedMinuteFileName { get; set; }
    public string? SignedMinuteFilePath { get; set; }

    public Guid RequestedById { get; set; }
    public Guid? ApprovedById { get; set; }
    public Guid? ActedAsDelegateForId { get; set; }
    public Guid? ConfirmedByHtId { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public Asset Asset { get; set; } = null!;
    public OrganizationUnit FromUnit { get; set; } = null!;
    public OrganizationUnit ToUnit { get; set; } = null!;
    public Location? FromLocation { get; set; }
    public Location? ToLocation { get; set; }
    public User RequestedBy { get; set; } = null!;
    public ICollection<TransferMinuteItem> Items { get; set; } = [];
}

/// <summary>
/// NTU HDSD / qlts.ntu.edu.vn: Danh sách nhiều phiên bản tài sản trong 1 biên bản điều chuyển nội bộ / gán nhân sự.
/// </summary>
public class TransferMinuteItem : BaseEntity
{
    public Guid TransferRequestId { get; set; }
    public Guid AssetId { get; set; }
    public Guid? FromLocationId { get; set; }
    public Guid? ToLocationId { get; set; }
    public Guid? ToAssignedUserId { get; set; }

    public TransferRequest TransferRequest { get; set; } = null!;
    public Asset Asset { get; set; } = null!;
    public Location? FromLocation { get; set; }
    public Location? ToLocation { get; set; }
    public User? ToAssignedUser { get; set; }
}

/// <summary>
/// WF-06 (Điều 27, 28, 29, 31): Hồ sơ Thanh lý / Bán / Tiêu hủy tài sản công.
/// </summary>
public class DisposalRequest : BaseEntity
{
    public string RequestNo { get; set; } = string.Empty;
    public Guid AssetId { get; set; }
    public DisposalMethod Method { get; set; }
    public DestroyTechnique DestroyTechnique { get; set; } = DestroyTechnique.NONE;
    public string Reason { get; set; } = string.Empty;

    /// <summary>BR-06: true nếu Nhà làm việc/Công trình >= 500 triệu (trình Bộ trưởng Bộ GD&ĐT).</summary>
    public bool RequiresMoetApproval { get; set; }

    // Quyết toán thu/chi xử lý (Điều 31)
    public decimal ProceedsAmount { get; set; }
    public decimal ExpenseAmount { get; set; }
    public decimal NetSupplementAmount { get; set; }
    public string? DecisionRefNo { get; set; }
    public WorkflowStatus Status { get; set; } = WorkflowStatus.PENDING_APPROVAL;

    public Guid RequestedById { get; set; }
    public Guid? ApprovedById { get; set; }
    public Guid? ActedAsDelegateForId { get; set; }
    public Guid? SalvagedAssetId { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public Asset Asset { get; set; } = null!;
    public User RequestedBy { get; set; } = null!;
}
