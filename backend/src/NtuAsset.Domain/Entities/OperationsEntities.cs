using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// WF-03 (Điều 12.4, 15.2.d, 17.7, 36.1): Phiếu đề nghị sửa chữa 01/BTBDSC & Bảo trì định kỳ.
/// </summary>
public class MaintenanceTicket : BaseEntity
{
    public string FormCode { get; set; } = string.Empty; // VD: 01/BTBDSC-2026-001
    public Guid AssetId { get; set; }
    public Guid ReportedById { get; set; }
    public MaintenanceType MaintenanceType { get; set; } = MaintenanceType.REPAIR_01_BTBDSC;
    public string IssueDescription { get; set; } = string.Empty;
    public string? ResolutionNote { get; set; }
    public decimal ActualCost { get; set; }

    /// <summary>Điều 36.1: Đánh dấu sáng kiến cải tiến / phục hồi máy móc thiết bị cũ để đề xuất khen thưởng.</summary>
    public bool IsRecoveryInitiative { get; set; }
    public bool IsUnrepairable { get; set; }
    public WorkflowStatus Status { get; set; } = WorkflowStatus.PENDING_REVIEW;
    public Guid? HandledByHtId { get; set; }

    /// <summary>Option 3 (SoD): Kỹ thuật viên được Phòng HT&amp;CNTT phân công trực tiếp thực hiện sửa chữa/bảo trì.</summary>
    public Guid? AssignedTechnicianId { get; set; }
    public string? TechnicianReportNote { get; set; }
    public bool TechnicianSuggestsUnrepairable { get; set; }
    public DateTimeOffset? TechnicianSubmittedAt { get; set; }

    public DateTimeOffset? CompletedAt { get; set; }

    public Asset Asset { get; set; } = null!;
    public User ReportedBy { get; set; } = null!;
    public User? AssignedTechnician { get; set; }
}

/// <summary>
/// WF-07 (Điều 30, 36.2): Báo sự cố QR xuyên đơn vị (BR-19) & Xử lý Mất/Hủy hoại + Bồi thường hiện vật (BR-20).
/// </summary>
public class IncidentReport : BaseEntity
{
    public string ReportNo { get; set; } = string.Empty;
    public Guid AssetId { get; set; }
    public Guid ReporterId { get; set; }

    /// <summary>BR-19 (Điều 30.3): True nếu người phát hiện không thuộc đơn vị đang quản lý tài sản.</summary>
    public bool IsCrossUnitReport { get; set; }
    public IncidentSeverity Severity { get; set; } = IncidentSeverity.DAMAGED;
    public string Description { get; set; } = string.Empty;
    public string? PhotoUrl { get; set; }

    public bool IsForceMajeure { get; set; }
    public CompensationType? CompensationType { get; set; }
    public decimal? CompensationAmount { get; set; }
    public Guid? ReplacementAssetId { get; set; }
    public string? ResolutionNote { get; set; }
    public WorkflowStatus Status { get; set; } = WorkflowStatus.PENDING_REVIEW;
    public DateTimeOffset? ResolvedAt { get; set; }

    public Asset Asset { get; set; } = null!;
    public User Reporter { get; set; } = null!;
}

/// <summary>
/// WF-08 (Điều 34): Đợt kiểm kê định kỳ 0h00 ngày 01/01, đột xuất hoặc tái cơ cấu đơn vị.
/// </summary>
public class AuditSession : BaseEntity
{
    public string SessionCode { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public AuditSessionType SessionType { get; set; } = AuditSessionType.ANNUAL_JAN01;
    public DateTimeOffset CutoffTimestamp { get; set; }
    public Guid? ScopeUnitId { get; set; }
    public AuditSessionStatus Status { get; set; } = AuditSessionStatus.IN_PROGRESS;
    public Guid CreatedById { get; set; }
    public DateTimeOffset? ClosedAt { get; set; }

    public OrganizationUnit? ScopeUnit { get; set; }
    public User CreatedBy { get; set; } = null!;
    public ICollection<AuditItem> Items { get; set; } = [];
}

public class AuditItem : BaseEntity
{
    public Guid SessionId { get; set; }
    public Guid? AssetId { get; set; }
    public string? SurplusAssetName { get; set; }
    public Guid? ExpectedLocationId { get; set; }
    public Guid? ActualLocationId { get; set; }
    public AuditResult Result { get; set; } = AuditResult.PENDING;
    public Guid? ScannedById { get; set; }
    public DateTimeOffset? ScannedAt { get; set; }

    /// <summary>BR-13 (Điều 34.3): Chênh lệch Thừa/Thiếu chờ Phòng Tài chính & BGH phê duyệt ghi tăng/giảm.</summary>
    public AdjustmentStatus AdjustmentStatus { get; set; } = AdjustmentStatus.NONE;
    public string? Note { get; set; }

    public AuditSession Session { get; set; } = null!;
    public Asset? Asset { get; set; }
    public Location? ExpectedLocation { get; set; }
    public Location? ActualLocation { get; set; }
}
