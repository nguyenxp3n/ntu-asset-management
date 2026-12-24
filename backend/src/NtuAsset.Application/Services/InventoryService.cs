using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

public class InventoryService(IAppDbContext db, IAuditLogService audit, AssetCatalogService catalog)
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> LicenseLocks = new();
    public async Task<List<ConsumableBatchDto>> ListConsumablesAsync(Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var query = db.ConsumableBatches
            .Include(c => c.Category)
            .Include(c => c.Unit)
            .AsQueryable();

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(c => subtree.Contains(c.UnitId));
        }

        var list = await query.OrderBy(c => c.BatchCode).ToListAsync(ct);

        return list.Select(c => new ConsumableBatchDto(
            c.Id, c.BatchCode, c.Name, c.CategoryId, c.Category.Name,
            c.UnitId, c.Unit.Name, c.IsConsumedOnUse, c.QuantityOnHand,
            c.MeasureUnit, c.ExpiryDate, c.ExpiryDate.HasValue && c.ExpiryDate.Value < today, c.UnitPrice)).ToList();
    }

    public async Task<ConsumableBatchDto> CreateConsumableAsync(Guid actorId, CreateConsumableRequest req, CancellationToken ct = default)
    {
        var code = req.BatchCode.Trim().ToUpperInvariant();
        var existingBatchCodes = await db.ConsumableBatches
            .Where(c => c.BatchCode.Length == code.Length)
            .Select(c => c.BatchCode)
            .ToListAsync(ct);
        if (existingBatchCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("CONSUMABLE_DUPLICATE", $"Mã lô vật tiêu hao '{code}' đã tồn tại.", 409);

        var cat = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == req.CategoryId, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục.", 404);
        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);

        var batch = new ConsumableBatch
        {
            BatchCode = code,
            Name = req.Name.Trim(),
            CategoryId = cat.Id,
            UnitId = unit.Id,
            IsConsumedOnUse = req.IsConsumedOnUse,
            QuantityOnHand = Math.Max(0, req.InitialQuantity),
            MeasureUnit = req.MeasureUnit.Trim(),
            ExpiryDate = req.ExpiryDate,
            UnitPrice = Math.Max(0, req.UnitPrice)
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(batch);
            db.Add(new ConsumableTransaction
            {
                BatchId = batch.Id,
                TxType = ConsumableTxType.STOCK_IN,
                QuantityDelta = batch.QuantityOnHand,
                ActorId = actorId,
                Reason = "Nhập kho lô vật tiêu hao mới"
            });
            audit.StageLog("ConsumableBatch", batch.Id, "CREATE_CONSUMABLE_BATCH", actorId,
                after: new { batch.BatchCode, batch.Name, batch.IsConsumedOnUse, batch.QuantityOnHand, batch.ExpiryDate });
            await db.SaveChangesAsync(token);
        }, ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new ConsumableBatchDto(batch.Id, batch.BatchCode, batch.Name, cat.Id, cat.Name,
            unit.Id, unit.Name, batch.IsConsumedOnUse, batch.QuantityOnHand, batch.MeasureUnit,
            batch.ExpiryDate, batch.ExpiryDate.HasValue && batch.ExpiryDate.Value < today, batch.UnitPrice);
    }

    public async Task<ConsumableBatchDto> UseConsumableAsync(
        Guid actorId, Guid batchId, UseConsumableRequest req, Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var batch = await db.ConsumableBatches.Include(c => c.Category).Include(c => c.Unit)
            .FirstOrDefaultAsync(c => c.Id == batchId, ct)
            ?? throw new DomainException("CONSUMABLE_NOT_FOUND", "Không tìm thấy lô vật tiêu hao.", 404);

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(batch.UnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xuất dùng vật tư tiêu hao thuộc đơn vị khác.", 403);
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        if (batch.ExpiryDate.HasValue && batch.ExpiryDate.Value < today)
            throw new DomainException("BR_09_EXPIRED_CANNOT_USE",
                "Lô vật tiêu hao đã hết hạn sử dụng. Vui lòng thực hiện thủ tục Hủy bỏ theo Điều 18.3 QĐ 686.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            batch.DeductStock(req.Quantity);
            db.Add(new ConsumableTransaction
            {
                BatchId = batch.Id,
                TxType = ConsumableTxType.STOCK_OUT_USE,
                QuantityDelta = -req.Quantity,
                ActorId = actorId,
                Reason = req.Reason.Trim()
            });
            audit.StageLog("ConsumableBatch", batch.Id, "USE_CONSUMABLE", actorId,
                after: new { batch.BatchCode, UsedQty = req.Quantity, Remaining = batch.QuantityOnHand });
            await db.SaveChangesAsync(token);
        }, ct);

        return new ConsumableBatchDto(batch.Id, batch.BatchCode, batch.Name, batch.CategoryId, batch.Category.Name,
            batch.UnitId, batch.Unit.Name, batch.IsConsumedOnUse, batch.QuantityOnHand, batch.MeasureUnit,
            batch.ExpiryDate, false, batch.UnitPrice);
    }

    /// <summary>
    /// BR-09 (Điều 18.3): Hủy bỏ vật tiêu hao hết hạn / hết giá trị sử dụng có xác nhận của Phòng Tài chính.
    /// </summary>
    public async Task<ConsumableBatchDto> DisposeExpiredConsumableAsync(
        Guid htAdminId, Guid batchId, DisposeExpiredConsumableRequest req, CancellationToken ct = default)
    {
        var batch = await db.ConsumableBatches.Include(c => c.Category).Include(c => c.Unit)
            .FirstOrDefaultAsync(c => c.Id == batchId, ct)
            ?? throw new DomainException("CONSUMABLE_NOT_FOUND", "Không tìm thấy lô vật tiêu hao.", 404);

        var now = DateTimeOffset.UtcNow;
        var financeRoles = await db.UserRoles
            .Include(ur => ur.User)
            .Where(ur => ur.UserId == req.FinanceConfirmerId
                         && ur.RoleCode == SystemRole.FINANCE_STAFF
                         && ur.User.IsActive)
            .ToListAsync(ct);
        if (!financeRoles.Any(ur => ur.IsCurrentlyValid(now)))
            throw new DomainException("BR_09_FINANCE_CONFIRM_REQUIRED",
                "Hủy bỏ vật tiêu hao hết hạn/hết giá trị sử dụng bắt buộc có xác nhận của cán bộ Phòng Tài chính đang hoạt động (Điều 18.3 QĐ 686).", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            batch.DeductStock(req.Quantity);
            db.Add(new ConsumableTransaction
            {
                BatchId = batch.Id,
                TxType = ConsumableTxType.EXPIRED_DISPOSAL,
                QuantityDelta = -req.Quantity,
                ActorId = htAdminId,
                ConfirmedByFinanceId = req.FinanceConfirmerId,
                Reason = req.Reason.Trim()
            });
            audit.StageLog("ConsumableBatch", batch.Id, "DISPOSE_EXPIRED_CONSUMABLE", htAdminId,
                after: new { batch.BatchCode, DisposedQty = req.Quantity, Remaining = batch.QuantityOnHand, req.FinanceConfirmerId });
            await db.SaveChangesAsync(token);
        }, ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new ConsumableBatchDto(batch.Id, batch.BatchCode, batch.Name, batch.CategoryId, batch.Category.Name,
            batch.UnitId, batch.Unit.Name, batch.IsConsumedOnUse, batch.QuantityOnHand, batch.MeasureUnit,
            batch.ExpiryDate, batch.ExpiryDate.HasValue && batch.ExpiryDate.Value < today, batch.UnitPrice);
    }

    public async Task<List<AssignableUserDto>> ListFinanceConfirmersAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var users = await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .Where(u => u.IsActive && u.UserRoles.Any(r => r.RoleCode == SystemRole.FINANCE_STAFF))
            .OrderBy(u => u.FullName)
            .ToListAsync(ct);

        return users
            .Where(u => u.UserRoles.Any(r => r.RoleCode == SystemRole.FINANCE_STAFF && r.IsCurrentlyValid(now)))
            .Select(u => new AssignableUserDto(u.Id, u.EmployeeCode, u.FullName, u.UnitId, u.Unit.Name))
            .ToList();
    }

    public async Task<ConsumableBatchDetailDto> GetConsumableDetailAsync(Guid id, Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var batch = await db.ConsumableBatches.Include(c => c.Category).Include(c => c.Unit)
            .FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new DomainException("CONSUMABLE_NOT_FOUND", "Không tìm thấy lô vật tiêu hao.", 404);

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(batch.UnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem chi tiết vật tư tiêu hao của đơn vị khác.", 403);
        }

        var txs = await db.ConsumableTransactions
            .Include(t => t.Actor)
            .Where(t => t.BatchId == id)
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new ConsumableTransactionDto(t.Id, t.TxType, t.QuantityDelta, t.Actor.FullName, t.Reason, t.CreatedAt))
            .ToListAsync(ct);

        var dto = new ConsumableBatchDto(batch.Id, batch.BatchCode, batch.Name, batch.CategoryId, batch.Category.Name,
            batch.UnitId, batch.Unit.Name, batch.IsConsumedOnUse, batch.QuantityOnHand, batch.MeasureUnit,
            batch.ExpiryDate, batch.ExpiryDate.HasValue && batch.ExpiryDate.Value < today, batch.UnitPrice);

        return new ConsumableBatchDetailDto(dto, txs);
    }

    public async Task<ConsumableBatchDto> UpdateConsumableAsync(Guid actorId, Guid id, UpdateConsumableRequest req, CancellationToken ct = default)
    {
        var batch = await db.ConsumableBatches.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new DomainException("CONSUMABLE_NOT_FOUND", "Không tìm thấy lô vật tiêu hao.", 404);
        var cat = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == req.CategoryId, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục.", 404);
        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);

        var before = new { batch.Name, batch.MeasureUnit, batch.ExpiryDate, batch.UnitPrice };
        await db.ExecuteInTransactionAsync(async token =>
        {
            batch.Name = req.Name.Trim();
            batch.CategoryId = cat.Id;
            batch.UnitId = unit.Id;
            batch.IsConsumedOnUse = req.IsConsumedOnUse;
            batch.MeasureUnit = req.MeasureUnit.Trim();
            batch.ExpiryDate = req.ExpiryDate;
            batch.UnitPrice = Math.Max(0, req.UnitPrice);
            batch.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("ConsumableBatch", batch.Id, "UPDATE_CONSUMABLE_BATCH", actorId,
                before: before, after: new { batch.Name, batch.MeasureUnit, batch.ExpiryDate, batch.UnitPrice });
            await db.SaveChangesAsync(token);
        }, ct);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        return new ConsumableBatchDto(batch.Id, batch.BatchCode, batch.Name, cat.Id, cat.Name,
            unit.Id, unit.Name, batch.IsConsumedOnUse, batch.QuantityOnHand, batch.MeasureUnit,
            batch.ExpiryDate, batch.ExpiryDate.HasValue && batch.ExpiryDate.Value < today, batch.UnitPrice);
    }

    public async Task DeleteConsumableAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var batch = await db.ConsumableBatches.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new DomainException("CONSUMABLE_NOT_FOUND", "Không tìm thấy lô vật tiêu hao.", 404);

        var hasOutTx = await db.ConsumableTransactions.AnyAsync(t => t.BatchId == id && t.TxType != ConsumableTxType.STOCK_IN, ct);
        if (hasOutTx)
            throw new DomainException("CONSUMABLE_HAS_USAGE", "Không thể xóa lô vật tiêu hao đã phát sinh xuất dùng hoặc hủy bỏ.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            var txs = await db.ConsumableTransactions.Where(t => t.BatchId == id).ToListAsync(token);
            db.RemoveRange(txs);
            audit.StageLog("ConsumableBatch", batch.Id, "DELETE_CONSUMABLE_BATCH", actorId,
                before: new { batch.BatchCode, batch.Name, batch.QuantityOnHand });
            db.Remove(batch);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<SoftwareLicenseDto>> ListLicensesAsync(Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var query = db.SoftwareLicenses
            .Include(l => l.ManagingUnit)
            .Include(l => l.Assignments)
            .AsQueryable();

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(l => subtree.Contains(l.ManagingUnitId));
        }

        var list = await query.OrderBy(l => l.Code).ToListAsync(ct);

        return list.Select(l => new SoftwareLicenseDto(
            l.Id, l.Code, l.Name, l.Vendor, l.LicenseKeyMasked, l.TotalSeats,
            l.Assignments.Count, l.ExpiryDate, l.OriginalCost, l.ManagingUnitId, l.ManagingUnit.Name)).ToList();
    }

    public async Task<SoftwareLicenseDto> CreateLicenseAsync(Guid actorId, CreateLicenseRequest req, CancellationToken ct = default)
    {
        var code = req.Code.Trim().ToUpperInvariant();
        var existingLicenseCodes = await db.SoftwareLicenses
            .Where(l => l.Code.Length == code.Length)
            .Select(l => l.Code)
            .ToListAsync(ct);
        if (existingLicenseCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("LICENSE_DUPLICATE", $"Mã phần mềm '{code}' đã tồn tại.", 409);

        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.ManagingUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị quản lý.", 404);

        var entity = new SoftwareLicense
        {
            Code = code,
            Name = req.Name.Trim(),
            Vendor = req.Vendor.Trim(),
            LicenseKeyMasked = req.LicenseKeyMasked?.Trim(),
            TotalSeats = Math.Max(1, req.TotalSeats),
            ExpiryDate = req.ExpiryDate,
            OriginalCost = Math.Max(0, req.OriginalCost),
            ManagingUnitId = unit.Id
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("SoftwareLicense", entity.Id, "CREATE_SOFTWARE_LICENSE", actorId,
                after: new { entity.Code, entity.Name, entity.TotalSeats, entity.OriginalCost });
            await db.SaveChangesAsync(token);
        }, ct);

        return new SoftwareLicenseDto(entity.Id, entity.Code, entity.Name, entity.Vendor,
            entity.LicenseKeyMasked, entity.TotalSeats, 0, entity.ExpiryDate, entity.OriginalCost, unit.Id, unit.Name);
    }

    public async Task<SoftwareLicenseDto> AssignLicenseSeatAsync(
        Guid actorId, Guid licenseId, AssignLicenseRequest req,
        Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        if (!req.AssetId.HasValue && !req.UserId.HasValue)
            throw new DomainException("ASSIGN_TARGET_REQUIRED", "Cần chọn thiết bị hoặc cán bộ nhận bản quyền.", 400);

        HashSet<Guid>? allowedUnits = restrictUnitId.HasValue
            ? await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct)
            : null;

        var sem = LicenseLocks.GetOrAdd(licenseId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var lic = await db.SoftwareLicenses.Include(l => l.ManagingUnit).Include(l => l.Assignments)
                .FirstOrDefaultAsync(l => l.Id == licenseId, ct)
                ?? throw new DomainException("LICENSE_NOT_FOUND", "Không tìm thấy bản quyền phần mềm.", 404);

            if (allowedUnits is not null && !allowedUnits.Contains(lic.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền cấp phát bản quyền phần mềm của đơn vị khác.", 403);

            if (req.AssetId.HasValue)
            {
                var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == req.AssetId.Value, ct)
                    ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy thiết bị được gán bản quyền.", 404);
                if (!canSeeStateSecret && asset.IsStateSecret)
                    throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy thiết bị được gán bản quyền.", 404);
                if (allowedUnits is not null && !allowedUnits.Contains(asset.ManagingUnitId))
                    throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Không được gán bản quyền cho thiết bị thuộc đơn vị khác.", 403);
            }

            if (req.UserId.HasValue)
            {
                var user = await db.Users.FirstOrDefaultAsync(u => u.Id == req.UserId.Value, ct)
                    ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ nhận bản quyền.", 404);
                if (!user.IsActive)
                    throw new DomainException("USER_INACTIVE", "Cán bộ nhận bản quyền đang bị khóa tài khoản.", 422);
                if (allowedUnits is not null && !allowedUnits.Contains(user.UnitId))
                    throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Không được gán bản quyền phần mềm cho cán bộ thuộc đơn vị khác.", 403);
            }

            if (lic.Assignments.Count >= lic.TotalSeats)
                throw new DomainException("LICENSE_SEATS_FULL", $"Đã cấp hết {lic.TotalSeats} bản quyền (seats).", 422);

            var duplicate = lic.Assignments.Any(a =>
                (req.AssetId.HasValue && req.UserId.HasValue && a.AssetId == req.AssetId && a.UserId == req.UserId) ||
                (req.AssetId.HasValue && !req.UserId.HasValue && a.AssetId == req.AssetId) ||
                (!req.AssetId.HasValue && req.UserId.HasValue && a.UserId == req.UserId));
            if (duplicate)
                throw new DomainException("LICENSE_ALREADY_ASSIGNED", "Thiết bị hoặc cán bộ này đã được cấp ghế bản quyền này.", 409);

            await db.ExecuteInTransactionAsync(async token =>
            {
                var assign = new LicenseAssignment { LicenseId = lic.Id, AssetId = req.AssetId, UserId = req.UserId };
                db.Add(assign);
                audit.StageLog("SoftwareLicense", lic.Id, "ASSIGN_LICENSE_SEAT", actorId,
                    after: new { lic.Code, req.AssetId, req.UserId });
                await db.SaveChangesAsync(token);
            }, ct);

            return new SoftwareLicenseDto(lic.Id, lic.Code, lic.Name, lic.Vendor, lic.LicenseKeyMasked,
                lic.TotalSeats, lic.Assignments.Count + 1, lic.ExpiryDate, lic.OriginalCost, lic.ManagingUnitId, lic.ManagingUnit.Name);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<SoftwareLicenseDetailDto> GetLicenseDetailAsync(
        Guid id, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var lic = await db.SoftwareLicenses
            .Include(l => l.ManagingUnit)
            .Include(l => l.Assignments)
            .FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("LICENSE_NOT_FOUND", "Không tìm thấy bản quyền phần mềm.", 404);

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(lic.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem chi tiết bản quyền của đơn vị khác.", 403);
        }

        var assigns = await db.LicenseAssignments
            .Include(a => a.Asset)
            .Include(a => a.User)
            .Where(a => a.LicenseId == id && (canSeeStateSecret || a.Asset == null || !a.Asset.IsStateSecret))
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new LicenseAssignmentDto(
                a.Id, a.AssetId, a.Asset != null ? a.Asset.AssetCode : null, a.Asset != null ? a.Asset.Name : null,
                a.UserId, a.User != null ? a.User.FullName : null, a.CreatedAt))
            .ToListAsync(ct);

        var dto = new SoftwareLicenseDto(lic.Id, lic.Code, lic.Name, lic.Vendor, lic.LicenseKeyMasked,
            lic.TotalSeats, lic.Assignments.Count, lic.ExpiryDate, lic.OriginalCost, lic.ManagingUnitId, lic.ManagingUnit.Name);
        return new SoftwareLicenseDetailDto(dto, assigns);
    }

    public async Task<SoftwareLicenseDto> UpdateLicenseAsync(Guid actorId, Guid id, UpdateLicenseRequest req, CancellationToken ct = default)
    {
        var lic = await db.SoftwareLicenses.Include(l => l.Assignments).FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("LICENSE_NOT_FOUND", "Không tìm thấy bản quyền phần mềm.", 404);
        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.ManagingUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị quản lý.", 404);

        if (req.TotalSeats < lic.Assignments.Count)
            throw new DomainException("LICENSE_SEATS_BELOW_ASSIGNED",
                $"Tổng số ghế ({req.TotalSeats}) không được nhỏ hơn số ghế đã cấp phát ({lic.Assignments.Count}).", 422);

        var before = new { lic.Name, lic.Vendor, lic.TotalSeats, lic.ExpiryDate, lic.OriginalCost };
        await db.ExecuteInTransactionAsync(async token =>
        {
            lic.Name = req.Name.Trim();
            lic.Vendor = req.Vendor.Trim();
            lic.LicenseKeyMasked = req.LicenseKeyMasked?.Trim();
            lic.TotalSeats = Math.Max(1, req.TotalSeats);
            lic.ExpiryDate = req.ExpiryDate;
            lic.OriginalCost = Math.Max(0, req.OriginalCost);
            lic.ManagingUnitId = unit.Id;
            lic.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("SoftwareLicense", lic.Id, "UPDATE_SOFTWARE_LICENSE", actorId,
                before: before, after: new { lic.Name, lic.Vendor, lic.TotalSeats, lic.ExpiryDate, lic.OriginalCost });
            await db.SaveChangesAsync(token);
        }, ct);

        return new SoftwareLicenseDto(lic.Id, lic.Code, lic.Name, lic.Vendor, lic.LicenseKeyMasked,
            lic.TotalSeats, lic.Assignments.Count, lic.ExpiryDate, lic.OriginalCost, unit.Id, unit.Name);
    }

    public async Task DeleteLicenseAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var lic = await db.SoftwareLicenses.Include(l => l.Assignments).FirstOrDefaultAsync(l => l.Id == id, ct)
            ?? throw new DomainException("LICENSE_NOT_FOUND", "Không tìm thấy bản quyền phần mềm.", 404);

        if (lic.Assignments.Count > 0)
            throw new DomainException("LICENSE_HAS_ASSIGNMENTS", "Không thể xóa bản quyền đang có thiết bị/cán bộ sử dụng. Hãy thu hồi ghế trước.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("SoftwareLicense", lic.Id, "DELETE_SOFTWARE_LICENSE", actorId, before: new { lic.Code, lic.Name });
            db.Remove(lic);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task UnassignLicenseSeatAsync(Guid actorId, Guid licenseId, Guid assignmentId, Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var lic = await db.SoftwareLicenses.FirstOrDefaultAsync(l => l.Id == licenseId, ct)
            ?? throw new DomainException("LICENSE_NOT_FOUND", "Không tìm thấy bản quyền phần mềm.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalog.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(lic.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền thu hồi bản quyền của đơn vị khác.", 403);
        }

        var assign = await db.LicenseAssignments.FirstOrDefaultAsync(a => a.Id == assignmentId && a.LicenseId == licenseId, ct)
            ?? throw new DomainException("ASSIGNMENT_NOT_FOUND", "Không tìm thấy bản ghi gán bản quyền.", 404);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("SoftwareLicense", licenseId, "UNASSIGN_LICENSE_SEAT", actorId, before: new { assign.AssetId, assign.UserId });
            db.Remove(assign);
            await db.SaveChangesAsync(token);
        }, ct);
    }
}
