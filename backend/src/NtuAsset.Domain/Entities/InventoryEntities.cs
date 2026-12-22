using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// Điều 18 QĐ 686: Vật tiêu hao (phân biệt 2 loại bằng IsConsumedOnUse).
/// </summary>
public class ConsumableBatch : BaseEntity
{
    public string BatchCode { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public Guid UnitId { get; set; }
    public bool IsConsumedOnUse { get; set; } = true;
    public int QuantityOnHand { get; set; }
    public string MeasureUnit { get; set; } = "Hộp";
    public DateOnly? ExpiryDate { get; set; }
    public decimal UnitPrice { get; set; }

    public AssetCategory Category { get; set; } = null!;
    public OrganizationUnit Unit { get; set; } = null!;
    public ICollection<ConsumableTransaction> Transactions { get; set; } = [];

    public void DeductStock(int qty)
    {
        if (qty <= 0) throw new DomainException("INVALID_QTY", "Số lượng phải lớn hơn 0.", 400);
        if (qty > QuantityOnHand)
            throw new DomainException("INSUFFICIENT_STOCK", $"Số lượng tồn kho không đủ (hiện còn {QuantityOnHand}).", 422);
        QuantityOnHand -= qty;
        UpdatedAt = DateTimeOffset.UtcNow;
    }
}

public class ConsumableTransaction : BaseEntity
{
    public Guid BatchId { get; set; }
    public ConsumableTxType TxType { get; set; }
    public int QuantityDelta { get; set; }
    public Guid ActorId { get; set; }

    /// <summary>BR-09 (Điều 18.3): Hủy bỏ vật tiêu hao hết hạn bắt buộc có xác nhận của Phòng Tài chính.</summary>
    public Guid? ConfirmedByFinanceId { get; set; }
    public string Reason { get; set; } = string.Empty;

    public ConsumableBatch Batch { get; set; } = null!;
    public User Actor { get; set; } = null!;
}

/// <summary>
/// Điều 7.1.b QĐ 686: Tài sản vô hình — Phần mềm ứng dụng, bản quyền, CSDL.
/// </summary>
public class SoftwareLicense : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Vendor { get; set; } = string.Empty;
    public string? LicenseKeyMasked { get; set; }
    public int TotalSeats { get; set; }
    public DateOnly? ExpiryDate { get; set; }
    public decimal OriginalCost { get; set; }
    public Guid ManagingUnitId { get; set; }

    public OrganizationUnit ManagingUnit { get; set; } = null!;
    public ICollection<LicenseAssignment> Assignments { get; set; } = [];
}

public class LicenseAssignment : BaseEntity
{
    public Guid LicenseId { get; set; }
    public Guid? AssetId { get; set; }
    public Guid? UserId { get; set; }
    public DateTimeOffset AssignedAt { get; set; } = DateTimeOffset.UtcNow;

    public SoftwareLicense License { get; set; } = null!;
    public Asset? Asset { get; set; }
    public User? User { get; set; }
}
