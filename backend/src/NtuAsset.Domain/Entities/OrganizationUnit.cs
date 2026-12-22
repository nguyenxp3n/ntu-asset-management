using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

public class OrganizationUnit : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid? ParentUnitId { get; set; }
    public UnitLevel Level { get; set; } = UnitLevel.AFFILIATED_UNIT;

    /// <summary>
    /// Đơn vị trực thuộc hạch toán độc lập (Điều 10.3.b & Điều 13.2 QĐ 686)
    /// được quyền tự công khai 01-04/CKTS trong phạm vi đơn vị.
    /// </summary>
    public bool IsIndependentAccounting { get; set; }
    public bool IsActive { get; set; } = true;

    public OrganizationUnit? ParentUnit { get; set; }
    public ICollection<OrganizationUnit> ChildUnits { get; set; } = [];
    public ICollection<Location> Locations { get; set; } = [];
    public ICollection<User> Users { get; set; } = [];

    public bool CanPublishOwnDisclosure() => IsIndependentAccounting && IsActive;
}
