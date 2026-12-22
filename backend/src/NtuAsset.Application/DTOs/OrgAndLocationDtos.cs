using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

public sealed record OrganizationUnitDto(
    Guid Id,
    string Code,
    string Name,
    Guid? ParentUnitId,
    string? ParentUnitName,
    UnitLevel Level,
    bool IsIndependentAccounting,
    bool IsActive,
    int UserCount,
    int LocationCount);

public sealed record CreateOrgUnitRequest(
    string Code,
    string Name,
    Guid? ParentUnitId,
    UnitLevel Level,
    bool IsIndependentAccounting);

public sealed record UpdateOrgUnitRequest(
    string Name,
    Guid? ParentUnitId,
    UnitLevel Level,
    bool IsIndependentAccounting,
    bool IsActive);

public sealed record LocationDto(
    Guid Id,
    string Code,
    string Name,
    Guid UnitId,
    string UnitName,
    Guid? ParentLocationId,
    string? ParentLocationName,
    LocationType LocationType,
    bool IsSharedFacility,
    bool IsActive);

public sealed record CreateLocationRequest(
    string Code,
    string Name,
    Guid UnitId,
    Guid? ParentLocationId,
    LocationType LocationType,
    bool IsSharedFacility);

public sealed record UpdateLocationRequest(
    string Name,
    Guid UnitId,
    Guid? ParentLocationId,
    LocationType LocationType,
    bool IsSharedFacility,
    bool IsActive);

public sealed record OrgUnitDetailDto(
    OrganizationUnitDto Unit,
    int AssetCount,
    List<OrganizationUnitDto> ChildUnits,
    List<LocationDto> Locations);

public sealed record LocationAssetBriefDto(
    Guid Id,
    string AssetCode,
    string Name,
    AssetStatus Status,
    decimal OriginalCost);

public sealed record LocationDetailDto(
    LocationDto Location,
    List<LocationDto> ChildRooms,
    List<LocationAssetBriefDto> Assets);
