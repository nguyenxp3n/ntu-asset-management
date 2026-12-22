using NtuAsset.Domain.Common;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// BR-16 (Điều 11.2.a QĐ 686): Cơ chế Hiệu trưởng ủy quyền ký duyệt cho Phó Hiệu trưởng.
/// </summary>
public class ApproverDelegation : BaseEntity
{
    public Guid DelegatorId { get; set; }
    public Guid DelegateId { get; set; }
    public string Scope { get; set; } = "ALL"; // ALL, TRANSFER, DISPOSAL, PROCUREMENT, AUDIT_ADJUSTMENT
    public string? DecisionRefNo { get; set; }
    public DateTimeOffset ValidFrom { get; set; }
    public DateTimeOffset ValidTo { get; set; }
    public bool IsRevoked { get; set; }

    public User Delegator { get; set; } = null!;
    public User Delegate { get; set; } = null!;

    public bool IsActiveAt(DateTimeOffset now) => !IsRevoked && now >= ValidFrom && now <= ValidTo;
}
