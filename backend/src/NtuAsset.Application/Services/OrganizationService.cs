using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;

namespace NtuAsset.Application.Services;

public class OrganizationService(IAppDbContext db, IAuditLogService audit)
{
    public async Task<List<OrganizationUnitDto>> ListUnitsAsync(CancellationToken ct = default)
    {
        var units = await db.OrganizationUnits
            .Include(u => u.ParentUnit)
            .OrderBy(u => u.Level).ThenBy(u => u.Code)
            .ToListAsync(ct);

        var userCounts = await db.Users
            .GroupBy(u => u.UnitId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var locationCounts = await db.Locations
            .GroupBy(l => l.UnitId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return units.Select(u => new OrganizationUnitDto(
            u.Id,
            u.Code,
            u.Name,
            u.ParentUnitId,
            u.ParentUnit?.Name,
            u.Level,
            u.IsIndependentAccounting,
            u.IsActive,
            userCounts.GetValueOrDefault(u.Id),
            locationCounts.GetValueOrDefault(u.Id))).ToList();
    }

    public async Task<OrganizationUnitDto> CreateUnitAsync(Guid actorId, CreateOrgUnitRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("ORG_INVALID_INPUT", "Mã đơn vị và Tên đơn vị là bắt buộc.", 400);

        bool duplicateCode;
        if (IsAscii(code))
        {
            var codeLower = code.ToLowerInvariant();
            duplicateCode = await db.OrganizationUnits.AnyAsync(u => u.Code.ToLower() == codeLower, ct);
        }
        else
        {
            var existingCodes = await db.OrganizationUnits
                .Where(u => u.Code.Length == code.Length)
                .Select(u => u.Code)
                .ToListAsync(ct);
            duplicateCode = existingCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        }

        if (duplicateCode)
            throw new DomainException("ORG_DUPLICATE_CODE", $"Mã đơn vị '{code}' đã tồn tại.", 409);

        OrganizationUnit? parent = null;
        if (request.ParentUnitId.HasValue)
        {
            parent = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.ParentUnitId.Value, ct)
                ?? throw new DomainException("ORG_PARENT_NOT_FOUND", "Không tìm thấy đơn vị cấp trên.", 404);
        }

        var entity = new OrganizationUnit
        {
            Code = code,
            Name = request.Name.Trim(),
            ParentUnitId = parent?.Id,
            Level = request.Level,
            IsIndependentAccounting = request.IsIndependentAccounting,
            IsActive = true
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("OrganizationUnit", entity.Id, "CREATE_ORG_UNIT", actorId,
                after: new { entity.Code, entity.Name, entity.Level, entity.IsIndependentAccounting });
            await db.SaveChangesAsync(token);
        }, ct);

        return new OrganizationUnitDto(
            entity.Id, entity.Code, entity.Name, entity.ParentUnitId, parent?.Name,
            entity.Level, entity.IsIndependentAccounting, entity.IsActive, 0, 0);
    }

    public async Task<OrganizationUnitDto> UpdateUnitAsync(Guid actorId, Guid id, UpdateOrgUnitRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("ORG_INVALID_INPUT", "Tên đơn vị là bắt buộc.", 400);

        var entity = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);

        if (request.ParentUnitId == id)
            throw new DomainException("ORG_INVALID_PARENT", "Đơn vị không thể là cấp trên của chính nó.", 400);

        if (request.ParentUnitId.HasValue)
        {
            var unitsParentMap = await db.OrganizationUnits
                .Select(u => new { u.Id, u.ParentUnitId })
                .ToDictionaryAsync(u => u.Id, u => u.ParentUnitId, ct);

            if (!unitsParentMap.ContainsKey(request.ParentUnitId.Value))
                throw new DomainException("ORG_PARENT_NOT_FOUND", "Không tìm thấy đơn vị cấp trên.", 404);

            var visited = new HashSet<Guid> { id };
            Guid? cursor = request.ParentUnitId.Value;
            while (cursor.HasValue)
            {
                if (!visited.Add(cursor.Value))
                    throw new DomainException("ORG_INVALID_PARENT", "Không thể chọn đơn vị cấp dưới làm đơn vị cấp trên (vòng lặp phân cấp).", 400);
                cursor = unitsParentMap.GetValueOrDefault(cursor.Value);
            }
        }

        var before = new { entity.Name, entity.Level, entity.IsIndependentAccounting, entity.IsActive };

        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.Name = request.Name.Trim();
            entity.ParentUnitId = request.ParentUnitId;
            entity.Level = request.Level;
            entity.IsIndependentAccounting = request.IsIndependentAccounting;
            entity.IsActive = request.IsActive;
            entity.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("OrganizationUnit", entity.Id, "UPDATE_ORG_UNIT", actorId,
                before: before,
                after: new { entity.Name, entity.Level, entity.IsIndependentAccounting, entity.IsActive });
            await db.SaveChangesAsync(token);
        }, ct);

        var parentName = entity.ParentUnitId.HasValue
            ? (await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == entity.ParentUnitId.Value, ct))?.Name
            : null;
        var userCount = await db.Users.CountAsync(u => u.UnitId == id, ct);
        var locCount = await db.Locations.CountAsync(l => l.UnitId == id, ct);

        return new OrganizationUnitDto(
            entity.Id, entity.Code, entity.Name, entity.ParentUnitId, parentName,
            entity.Level, entity.IsIndependentAccounting, entity.IsActive, userCount, locCount);
    }

    public async Task<OrgUnitDetailDto> GetUnitDetailAsync(Guid id, CancellationToken ct = default)
    {
        var allUnits = await ListUnitsAsync(ct);
        var unit = allUnits.FirstOrDefault(u => u.Id == id)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);
        var childUnits = allUnits.Where(u => u.ParentUnitId == id).ToList();
        var locations = await ListLocationsAsync(id, ct);
        var assetCount = await db.Assets.CountAsync(a => a.ManagingUnitId == id, ct);
        return new OrgUnitDetailDto(unit, assetCount, childUnits, locations);
    }

    public async Task DeleteUnitAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var entity = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == id, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);

        if (await db.OrganizationUnits.AnyAsync(u => u.ParentUnitId == id, ct))
            throw new DomainException("ORG_HAS_CHILDREN", "Không thể xóa đơn vị đang có đơn vị trực thuộc. Hãy chuyển hoặc xóa đơn vị con trước.", 422);
        if (await db.Users.AnyAsync(u => u.UnitId == id, ct))
            throw new DomainException("ORG_HAS_USERS", "Không thể xóa đơn vị đang có tài khoản cán bộ/giảng viên.", 422);
        if (await db.Locations.AnyAsync(l => l.UnitId == id, ct))
            throw new DomainException("ORG_HAS_LOCATIONS", "Không thể xóa đơn vị đang quản lý tòa nhà hoặc phòng học.", 422);
        if (await db.Assets.AnyAsync(a => a.ManagingUnitId == id, ct))
            throw new DomainException("ORG_HAS_ASSETS", "Không thể xóa đơn vị đang quản lý tài sản công. Hãy thực hiện Tái cơ cấu/Điều chuyển tài sản trước.", 422);
        if (await db.ProcurementPlans.AnyAsync(p => p.UnitId == id, ct) ||
            await db.ConsumableBatches.AnyAsync(c => c.UnitId == id, ct) ||
            await db.SoftwareLicenses.AnyAsync(s => s.ManagingUnitId == id, ct) ||
            await db.AuditSessions.AnyAsync(s => s.ScopeUnitId == id, ct) ||
            await db.AssetDocuments.AnyAsync(d => d.PhysicalArchiveUnitId == id, ct) ||
            await db.TransferRequests.AnyAsync(t => t.FromUnitId == id || t.ToUnitId == id, ct))
            throw new DomainException("ORG_HAS_RECORDS", "Không thể xóa đơn vị đang có kế hoạch mua sắm, vật tư tiêu hao, bản quyền phần mềm, kiểm kê, điều chuyển hoặc lưu trữ hồ sơ.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("OrganizationUnit", entity.Id, "DELETE_ORG_UNIT", actorId,
                before: new { entity.Code, entity.Name, entity.Level });
            db.Remove(entity);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<LocationDto>> ListLocationsAsync(Guid? unitId, CancellationToken ct = default)
    {
        var query = db.Locations
            .Include(l => l.Unit)
            .Include(l => l.ParentLocation)
            .Include(l => l.CustodianUser)
            .AsQueryable();

        if (unitId.HasValue) query = query.Where(l => l.UnitId == unitId.Value);

        var items = await query.OrderBy(l => l.LocationType).ThenBy(l => l.Code).ToListAsync(ct);
        return items.Select(l => new LocationDto(
            l.Id, l.Code, l.Name, l.UnitId, l.Unit.Name,
            l.ParentLocationId, l.ParentLocation?.Name, l.LocationType, l.IsSharedFacility, l.IsActive,
            l.CustodianUserId, l.CustodianUser?.FullName)).ToList();
    }

    public async Task<LocationDto> CreateLocationAsync(Guid actorId, CreateLocationRequest request, CancellationToken ct = default)
    {
        var code = request.Code.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("LOCATION_INVALID_INPUT", "Mã và Tên địa điểm/phòng là bắt buộc.", 400);

        bool duplicateLoc;
        if (IsAscii(code))
        {
            var codeLower = code.ToLowerInvariant();
            duplicateLoc = await db.Locations.AnyAsync(l => l.Code.ToLower() == codeLower, ct);
        }
        else
        {
            var existingLocCodes = await db.Locations
                .Where(l => l.Code.Length == code.Length)
                .Select(l => l.Code)
                .ToListAsync(ct);
            duplicateLoc = existingLocCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        }

        if (duplicateLoc)
            throw new DomainException("LOCATION_DUPLICATE_CODE", $"Mã địa điểm '{code}' đã tồn tại.", 409);

        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị quản lý.", 404);

        Location? parent = null;
        if (request.ParentLocationId.HasValue)
        {
            parent = await db.Locations.FirstOrDefaultAsync(l => l.Id == request.ParentLocationId.Value, ct)
                ?? throw new DomainException("LOCATION_PARENT_NOT_FOUND", "Không tìm thấy địa điểm cấp trên.", 404);
        }

        User? custodian = null;
        if (request.CustodianUserId.HasValue)
        {
            custodian = await db.Users.FirstOrDefaultAsync(u => u.Id == request.CustodianUserId.Value, ct)
                ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ/KTV phụ trách phòng.", 404);
            if (!custodian.IsActive)
                throw new DomainException("USER_INACTIVE", "Cán bộ/KTV phụ trách phòng đang bị khóa tài khoản.", 422);
        }

        var entity = new Location
        {
            Code = code,
            Name = request.Name.Trim(),
            UnitId = unit.Id,
            ParentLocationId = parent?.Id,
            LocationType = request.LocationType,
            IsSharedFacility = request.IsSharedFacility,
            CustodianUserId = custodian?.Id,
            IsActive = true
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("Location", entity.Id, "CREATE_LOCATION", actorId,
                after: new { entity.Code, entity.Name, UnitCode = unit.Code, entity.LocationType, entity.IsSharedFacility, entity.CustodianUserId });
            await db.SaveChangesAsync(token);
        }, ct);

        return new LocationDto(
            entity.Id, entity.Code, entity.Name, unit.Id, unit.Name,
            entity.ParentLocationId, parent?.Name, entity.LocationType, entity.IsSharedFacility, entity.IsActive,
            entity.CustodianUserId, custodian?.FullName);
    }

    public async Task<LocationDetailDto> GetLocationDetailAsync(Guid id, CancellationToken ct = default)
    {
        var loc = await db.Locations
            .Include(l => l.Unit)
            .Include(l => l.ParentLocation)
            .Include(l => l.CustodianUser)
            .FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy địa điểm/phòng.", 404);

        var childRooms = await db.Locations
            .Include(l => l.Unit)
            .Include(l => l.ParentLocation)
            .Include(l => l.CustodianUser)
            .Where(l => l.ParentLocationId == id)
            .OrderBy(l => l.Code)
            .Select(l => new LocationDto(
                l.Id, l.Code, l.Name, l.UnitId, l.Unit.Name,
                l.ParentLocationId, l.ParentLocation != null ? l.ParentLocation.Name : null,
                l.LocationType, l.IsSharedFacility, l.IsActive,
                l.CustodianUserId, l.CustodianUser != null ? l.CustodianUser.FullName : null))
            .ToListAsync(ct);

        var assets = await db.Assets
            .Where(a => a.CurrentLocationId == id || a.HomeLocationId == id)
            .OrderBy(a => a.AssetCode)
            .Select(a => new LocationAssetBriefDto(a.Id, a.AssetCode, a.Name, a.Status, a.OriginalCost))
            .ToListAsync(ct);

        var dto = new LocationDto(loc.Id, loc.Code, loc.Name, loc.UnitId, loc.Unit.Name,
            loc.ParentLocationId, loc.ParentLocation?.Name, loc.LocationType, loc.IsSharedFacility, loc.IsActive,
            loc.CustodianUserId, loc.CustodianUser?.FullName);

        return new LocationDetailDto(dto, childRooms, assets);
    }

    public async Task<LocationDto> UpdateLocationAsync(Guid actorId, Guid id, UpdateLocationRequest request, CancellationToken ct = default)
    {
        var entity = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy địa điểm/phòng.", 404);

        if (string.IsNullOrWhiteSpace(request.Name))
            throw new DomainException("LOCATION_INVALID_INPUT", "Tên địa điểm/phòng là bắt buộc.", 400);
        if (request.ParentLocationId == id)
            throw new DomainException("LOCATION_INVALID_PARENT", "Địa điểm không thể thuộc chính nó.", 400);

        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị quản lý.", 404);

        Location? parent = null;
        if (request.ParentLocationId.HasValue)
        {
            parent = await db.Locations.FirstOrDefaultAsync(l => l.Id == request.ParentLocationId.Value, ct)
                ?? throw new DomainException("LOCATION_PARENT_NOT_FOUND", "Không tìm thấy tòa nhà/địa điểm cấp trên.", 404);

            var locParentMap = await db.Locations
                .Select(l => new { l.Id, l.ParentLocationId })
                .ToDictionaryAsync(l => l.Id, l => l.ParentLocationId, ct);

            var visited = new HashSet<Guid> { id };
            Guid? cursor = parent.Id;
            while (cursor.HasValue)
            {
                if (!visited.Add(cursor.Value))
                    throw new DomainException("LOCATION_INVALID_PARENT", "Không thể chọn địa điểm cấp dưới làm địa điểm cấp trên (vòng lặp phân cấp).", 400);
                cursor = locParentMap.GetValueOrDefault(cursor.Value);
            }
        }

        User? custodian = null;
        if (request.CustodianUserId.HasValue)
        {
            custodian = await db.Users.FirstOrDefaultAsync(u => u.Id == request.CustodianUserId.Value, ct)
                ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ/KTV phụ trách phòng.", 404);
            if (!custodian.IsActive)
                throw new DomainException("USER_INACTIVE", "Cán bộ/KTV phụ trách phòng đang bị khóa tài khoản.", 422);
        }

        var before = new { entity.Name, entity.UnitId, entity.ParentLocationId, entity.LocationType, entity.IsSharedFacility, entity.IsActive, entity.CustodianUserId };

        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.Name = request.Name.Trim();
            entity.UnitId = unit.Id;
            entity.ParentLocationId = parent?.Id;
            entity.LocationType = request.LocationType;
            entity.IsSharedFacility = request.IsSharedFacility;
            entity.IsActive = request.IsActive;
            entity.CustodianUserId = custodian?.Id;
            entity.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("Location", entity.Id, "UPDATE_LOCATION", actorId,
                before: before,
                after: new { entity.Name, UnitCode = unit.Code, entity.ParentLocationId, entity.LocationType, entity.IsSharedFacility, entity.IsActive, entity.CustodianUserId });
            await db.SaveChangesAsync(token);
        }, ct);

        return new LocationDto(
            entity.Id, entity.Code, entity.Name, unit.Id, unit.Name,
            entity.ParentLocationId, parent?.Name, entity.LocationType, entity.IsSharedFacility, entity.IsActive,
            entity.CustodianUserId, custodian?.FullName);
    }

    public async Task DeleteLocationAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var entity = await db.Locations.FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy địa điểm/phòng.", 404);

        if (await db.Locations.AnyAsync(l => l.ParentLocationId == id, ct))
            throw new DomainException("LOCATION_HAS_CHILDREN", "Không thể xóa tòa nhà/khu vực đang chứa các phòng trực thuộc.", 422);
        if (await db.Assets.AnyAsync(a => a.HomeLocationId == id || a.CurrentLocationId == id, ct))
            throw new DomainException("LOCATION_HAS_ASSETS", "Không thể xóa phòng/địa điểm đang có tài sản đặt tại đây.", 422);
        if (await db.TransferRequests.AnyAsync(t => t.FromLocationId == id || t.ToLocationId == id, ct) ||
            await db.TransferMinuteItems.AnyAsync(i => i.FromLocationId == id || i.ToLocationId == id, ct) ||
            await db.AuditItems.AnyAsync(i => i.ExpectedLocationId == id || i.ActualLocationId == id, ct))
            throw new DomainException("LOCATION_REFERENCED", "Không thể xóa địa điểm đã phát sinh chứng từ điều chuyển hoặc kiểm kê.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("Location", entity.Id, "DELETE_LOCATION", actorId,
                before: new { entity.Code, entity.Name, entity.LocationType });
            db.Remove(entity);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<AuditLogDto>> ListAuditLogsAsync(int take = 100, CancellationToken ct = default)
    {
        var logs = await db.AuditLogs
            .Include(a => a.Actor)
            .OrderByDescending(a => a.OccurredAt)
            .Take(Math.Clamp(take, 1, 500))
            .ToListAsync(ct);

        return logs.Select(a => new AuditLogDto(
            a.Id,
            a.EntityName,
            a.EntityId,
            a.Action,
            a.ActorId,
            a.Actor.EmployeeCode,
            a.Actor.FullName,
            a.ActedAsDelegateForId,
            a.DocumentRefNo,
            a.BeforeJson?.RootElement.GetRawText(),
            a.AfterJson?.RootElement.GetRawText(),
            a.OccurredAt)).ToList();
    }

    private static bool IsAscii(string value) => value.All(c => c < 128);
}
