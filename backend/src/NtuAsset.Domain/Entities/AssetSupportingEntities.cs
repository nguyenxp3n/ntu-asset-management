using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// BR-22 (Điều 17.4 & Điều 35.1 QĐ 686): Hồ sơ số hóa đính kèm + truy vết đơn vị lưu bản cứng gốc.
/// </summary>
public class AssetDocument : BaseEntity
{
    public Guid AssetId { get; set; }
    public string DocType { get; set; } = "INVOICE"; // INVOICE, CONTRACT, HANDOVER_MINUTES, DECISION, TECHNICAL_MANUAL
    public string FileName { get; set; } = string.Empty;
    public string FileUrl { get; set; } = string.Empty;
    public Guid PhysicalArchiveUnitId { get; set; }
    public string? ArchiveLocationNote { get; set; }
    public Guid UploadedById { get; set; }

    public Asset Asset { get; set; } = null!;
    public OrganizationUnit PhysicalArchiveUnit { get; set; } = null!;
    public User UploadedBy { get; set; } = null!;
}

/// <summary>
/// BR-15 (Điều 33 QĐ 686): Lịch sử đánh giá lại giá trị tài sản công.
/// </summary>
public class AssetRevaluation : BaseEntity
{
    public Guid AssetId { get; set; }
    public RevaluationReason Reason { get; set; }
    public decimal OldOriginalCost { get; set; }
    public decimal NewOriginalCost { get; set; }
    public string DecisionNo { get; set; } = string.Empty;
    public string? Note { get; set; }
    public Guid ApprovedById { get; set; }
    public DateTimeOffset RevaluedAt { get; set; } = DateTimeOffset.UtcNow;

    public Asset Asset { get; set; } = null!;
    public User ApprovedBy { get; set; } = null!;
}
