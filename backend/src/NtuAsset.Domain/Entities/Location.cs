using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

public class Location : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid UnitId { get; set; }
    public Guid? ParentLocationId { get; set; }
    public LocationType LocationType { get; set; } = LocationType.ROOM;
    public bool IsSharedFacility { get; set; }
    public bool IsActive { get; set; } = true;

    public OrganizationUnit Unit { get; set; } = null!;
    public Location? ParentLocation { get; set; }
    public ICollection<Location> ChildLocations { get; set; } = [];
}
