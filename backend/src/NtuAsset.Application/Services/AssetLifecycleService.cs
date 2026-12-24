using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

public class AssetLifecycleService(
    IAppDbContext db,
    IAuditLogService audit,
    DelegationService delegationService,
    AssetCatalogService catalogService)
{
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> TransferLocks = new();
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> DisposalLocks = new();
    /// <summary>
    /// WF-02 (Điều 16, 17.6): Cấp phát bàn giao từ kho (IN_STOCK -> IN_USE) có kiểm tra định mức BR-04 & xác nhận Phòng HT&CNTT BR-03.
    /// </summary>
    public async Task<AllocateAssetResult> AllocateFromStockAsync(
        Guid htAdminId, Guid assetId, AllocateAssetRequest req, CancellationToken ct = default)
    {
        var asset = await catalogService.QueryAssetsWithIncludes().FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.Status != AssetStatus.IN_STOCK)
            throw new DomainException("BR_02_MUST_BE_IN_STOCK", $"Chỉ được cấp phát tài sản đang trong kho IN_STOCK (hiện tại: {asset.Status}).", 422);

        var targetUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.ManagingUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị nhận bàn giao.", 404);

        var targetLoc = await db.Locations.FirstOrDefaultAsync(l => l.Id == req.HomeLocationId, ct)
            ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy phòng/vị trí nhận bàn giao.", 404);
        if (!targetLoc.IsActive)
            throw new DomainException("LOCATION_INACTIVE", "Phòng/vị trí nhận bàn giao đang ngừng hoạt động.", 422);

        if (req.AssignedUserId.HasValue)
        {
            var assignee = await db.Users.FirstOrDefaultAsync(u => u.Id == req.AssignedUserId.Value, ct)
                ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ nhận bàn giao.", 404);
            if (!assignee.IsActive)
                throw new DomainException("USER_INACTIVE", "Cán bộ nhận bàn giao đang bị khóa tài khoản.", 422);
        }

        if (req.OperatorUserId.HasValue)
        {
            var opUser = await db.Users.FirstOrDefaultAsync(u => u.Id == req.OperatorUserId.Value, ct)
                ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ/KTV vận hành thiết bị.", 404);
            if (!opUser.IsActive)
                throw new DomainException("USER_INACTIVE", "Cán bộ/KTV vận hành thiết bị đang bị khóa tài khoản.", 422);
        }

        // BR-04: Kiểm tra tiêu chuẩn định mức của đơn vị đích
        var quota = await db.QuotaStandards
            .Where(q => q.AssetCategoryId == asset.Model.CategoryId && q.ApprovalStatus == WorkflowStatus.APPROVED)
            .OrderBy(q => q.Code)
            .FirstOrDefaultAsync(ct);

        var exceedsQuota = false;
        string? warningMsg = null;
        if (quota is not null)
        {
            var currentCount = await db.Assets.CountAsync(a =>
                a.ManagingUnitId == targetUnit.Id &&
                a.Model.CategoryId == asset.Model.CategoryId &&
                a.Status == AssetStatus.IN_USE, ct);

            if (currentCount + 1 > quota.MaxQuantityPerUnit)
            {
                exceedsQuota = true;
                warningMsg = $"Cảnh báo BR-04: Đơn vị {targetUnit.Name} sau cấp phát có {currentCount + 1}/{quota.MaxQuantityPerUnit} tài sản vượt định mức '{quota.Name}'.";
                if (string.IsNullOrWhiteSpace(req.QuotaExceptionReason))
                    throw new DomainException("BR_04_QUOTA_EXCEEDED_REASON_REQUIRED",
                        warningMsg + " Vui lòng ghi rõ lý do ngoại lệ hoặc văn bản phê duyệt.", 422);
            }
        }

        var putInUse = req.PutInUseDate ?? DateOnly.FromDateTime(DateTime.UtcNow);

        await db.ExecuteInTransactionAsync(async token =>
        {
            asset.Status = AssetStatus.IN_USE;
            asset.ManagingUnitId = targetUnit.Id;
            asset.HomeLocationId = targetLoc.Id;
            asset.CurrentLocationId = targetLoc.Id;
            asset.AssignedUserId = req.AssignedUserId;
            asset.OperatorUserId = req.OperatorUserId;
            asset.PutInUseDate = putInUse;
            asset.QuotaStandardId = quota?.Id;
            if (asset.Model.MaintenanceIntervalDays.HasValue)
                asset.NextMaintenanceDueDate = putInUse.AddDays(asset.Model.MaintenanceIntervalDays.Value);
            asset.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("Asset", asset.Id, "ALLOCATE_FROM_STOCK", htAdminId,
                before: new { Status = "IN_STOCK" },
                after: new { Status = "IN_USE", Unit = targetUnit.Code, Location = targetLoc.Code, exceedsQuota, req.QuotaExceptionReason },
                documentRefNo: req.DocumentRefNo);
            await db.SaveChangesAsync(token);
        }, ct);

        var refreshed = await catalogService.QueryAssetsWithIncludes().FirstAsync(a => a.Id == asset.Id, ct);
        return new AllocateAssetResult(AssetCatalogService.MapAsset(refreshed), exceedsQuota, warningMsg);
    }

    /// <summary>
    /// WF-05 (Điều 25): Thu hồi tài sản về Trường (RECLAIMED) & khóa tháo dỡ bộ phận BR-07.
    /// </summary>
    public async Task<AssetDto> ReclaimAssetAsync(Guid actorId, Guid assetId, ReclaimAssetRequest req, CancellationToken ct = default)
    {
        var asset = await catalogService.QueryAssetsWithIncludes().FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.Status != AssetStatus.IN_USE)
            throw new DomainException("INVALID_STATUS_FOR_RECLAIM", "Chỉ được thu hồi tài sản đang ở trạng thái IN_USE.", 422);

        var htUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Code == "P_HTCNTT", ct);
        var prevUnit = asset.ManagingUnit.Code;

        await db.ExecuteInTransactionAsync(async token =>
        {
            asset.Status = AssetStatus.RECLAIMED;
            if (htUnit is not null) asset.ManagingUnitId = htUnit.Id;
            asset.AssignedUserId = null;
            asset.OperatorUserId = null;
            asset.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("Asset", asset.Id, "RECLAIM_ASSET", actorId,
                before: new { Status = "IN_USE", Unit = prevUnit },
                after: new { Status = "RECLAIMED", req.Reason },
                documentRefNo: req.DecisionRefNo);
            await db.SaveChangesAsync(token);
        }, ct);

        var refreshed = await catalogService.QueryAssetsWithIncludes().FirstAsync(a => a.Id == asset.Id, ct);
        return AssetCatalogService.MapAsset(refreshed);
    }

    /// <summary>
    /// WF-04A (Điều chuyển nội bộ) & WF-04B (Điều chuyển liên đơn vị).
    /// Chặn cứng BR-05 (đang cho thuê/liên kết) và khóa PaymentAmount = 0 (Điều 26.4).
    /// </summary>
    public async Task<List<TransferRequestDto>> ListTransfersAsync(
        Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.FromUnit)
            .Include(t => t.ToUnit)
            .Include(t => t.FromLocation)
            .Include(t => t.ToLocation)
            .Include(t => t.RequestedBy)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .Include(t => t.Items).ThenInclude(i => i.FromLocation)
            .Include(t => t.Items).ThenInclude(i => i.ToLocation)
            .Include(t => t.Items).ThenInclude(i => i.ToAssignedUser)
            .AsQueryable();

        if (!canSeeStateSecret)
            query = query.Where(t => !t.Asset.IsStateSecret && !t.Items.Any(i => i.Asset.IsStateSecret));

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(t => subtree.Contains(t.FromUnitId) || subtree.Contains(t.ToUnitId));
        }

        var list = await query.OrderByDescending(t => t.CreatedAt).ToListAsync(ct);
        return list.Select(MapTransfer).ToList();
    }

    /// <summary>
    /// NTU HDSD mục 5 & 6: Tạo Biên bản điều chuyển nội bộ / Gán nhân sự sử dụng gom NHIỀU tài sản cùng lúc.
    /// </summary>
    public async Task<TransferRequestDto> CreateBulkTransferMinuteAsync(
        Guid actorId, Guid actorUnitId, bool isHtAdmin, CreateBulkTransferMinuteRequest req,
        bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var distinctIds = req.AssetIds?.Distinct().ToList() ?? [];
        if (distinctIds.Count == 0)
            throw new DomainException("MINUTE_EMPTY_ASSETS", "Vui lòng chọn ít nhất 01 tài sản cho biên bản.", 400);

        var assets = await catalogService.QueryAssetsWithIncludes()
            .Where(a => distinctIds.Contains(a.Id))
            .ToListAsync(ct);
        if (assets.Count != distinctIds.Count)
            throw new DomainException("ASSET_NOT_FOUND", "Một hoặc nhiều tài sản trong danh sách không tồn tại.", 404);

        var toUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.ToUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị đích.", 404);

        var allowedUnits = isHtAdmin ? null : await catalogService.GetUnitSubtreeIdsAsync(actorUnitId, ct);
        await ValidateTargetLocationAndUserAsync(req.ToLocationId, req.ToAssignedUserId, ct);

        foreach (var a in assets)
        {
            if (a.IsStateSecret && !canSeeStateSecret)
                throw new DomainException("ASSET_NOT_FOUND", "Một hoặc nhiều tài sản trong danh sách không tồn tại.", 404);
            a.EnsureTransferable();
            if (allowedUnits is not null && !allowedUnits.Contains(a.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", $"Tài sản {a.AssetCode} không thuộc đơn vị bạn.", 403);
            if (a.ManagingUnitId != toUnit.Id)
                throw new DomainException("TRANSFER_SCOPE_MISMATCH", $"Biên bản nội bộ chỉ gom tài sản trong cùng đơn vị ({toUnit.Name}).", 400);
        }

        var seq = await db.TransferRequests.CountAsync(ct) + 1;
        var reqNo = string.IsNullOrWhiteSpace(req.RequestNo)
            ? $"{(req.IsUserAssignment ? "GN" : "BBDC")}-{DateTime.UtcNow:yyyy}-{seq:D2}-{Random.Shared.Next(10, 99)}"
            : req.RequestNo.Trim();

        var existingRequestNos = await db.TransferRequests
            .Where(t => t.RequestNo.Length == reqNo.Length)
            .Select(t => t.RequestNo)
            .ToListAsync(ct);
        if (existingRequestNos.Any(c => string.Equals(c, reqNo, StringComparison.OrdinalIgnoreCase)))
            throw new DomainException("DUPLICATE_REQUEST_NO", $"Số biên bản '{reqNo}' đã tồn tại.", 409);

        var first = assets[0];
        var minute = new TransferRequest
        {
            RequestNo = reqNo,
            MinuteDate = req.MinuteDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
            AssetId = first.Id,
            Scope = TransferScope.INTRA_UNIT,
            IsUserAssignment = req.IsUserAssignment,
            IsLocked = false,
            FromUnitId = first.ManagingUnitId,
            ToUnitId = toUnit.Id,
            FromLocationId = first.CurrentLocationId,
            ToLocationId = req.ToLocationId,
            ToAssignedUserId = req.ToAssignedUserId,
            Reason = string.IsNullOrWhiteSpace(req.Reason)
                ? (req.IsUserAssignment ? "Gán nhân sự sử dụng tài sản" : "Điều chuyển nội bộ giữa các bộ phận")
                : req.Reason.Trim(),
            PaymentAmount = 0m,
            RequestedById = actorId,
            ApprovedById = actorId,
            Status = WorkflowStatus.COMPLETED,
            CompletedAt = DateTimeOffset.UtcNow
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(minute);
            foreach (var a in assets)
            {
                db.Add(new TransferMinuteItem
                {
                    TransferRequestId = minute.Id,
                    AssetId = a.Id,
                    FromLocationId = a.CurrentLocationId,
                    ToLocationId = req.IsUserAssignment ? a.CurrentLocationId : (req.ToLocationId ?? a.CurrentLocationId),
                    ToAssignedUserId = req.ToAssignedUserId
                });
                if (!req.IsUserAssignment && req.ToLocationId.HasValue)
                    a.CurrentLocationId = req.ToLocationId.Value;
                if (req.ToAssignedUserId.HasValue)
                    a.AssignedUserId = req.ToAssignedUserId.Value;
                a.UpdatedAt = DateTimeOffset.UtcNow;
            }

            // Gửi thông báo đến Phòng HT&CNTT, Phòng Tài chính và Trưởng đơn vị chủ quản (Điều 26.3 & Option 3 SoD)
            var notifyRecipients = await db.Users
                .Where(u => u.IsActive && u.Id != actorId && (
                    u.UserRoles.Any(r => r.RoleCode == SystemRole.INFRA_IT_ADMIN || r.RoleCode == SystemRole.FINANCE_STAFF) ||
                    (u.UnitId == toUnit.Id && u.UserRoles.Any(r => r.RoleCode == SystemRole.UNIT_MANAGER))))
                .Select(u => u.Id).Distinct().ToListAsync(token);

            foreach (var uid in notifyRecipients)
            {
                db.Add(new Notification
                {
                    RecipientUserId = uid,
                    Category = "INTRA_UNIT_TRANSFER",
                    Title = $"Thông báo biên bản nội bộ ({minute.RequestNo})",
                    Message = $"Đơn vị {toUnit.Name} đã lập biên bản {(req.IsUserAssignment ? "gán nhân sự" : "điều chuyển nội bộ")} {minute.RequestNo} gồm {assets.Count} tài sản."
                });
            }

            audit.StageLog("TransferRequest", minute.Id,
                req.IsUserAssignment ? "BULK_ASSIGN_USER_MINUTE" : "BULK_INTRA_TRANSFER_MINUTE",
                actorId,
                after: new { minute.RequestNo, minute.MinuteDate, Count = assets.Count, minute.IsUserAssignment, ToUnit = toUnit.Code },
                documentRefNo: minute.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(minute.Id, ct);
    }

    private static bool HasStateSecretAsset(TransferRequest t)
        => (t.Asset?.IsStateSecret ?? false) || t.Items.Any(i => i.Asset?.IsStateSecret == true);

    public async Task<TransferRequestDto> AddMinuteItemsAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid transferId, AddTransferMinuteItemsRequest req,
        bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        var allowedUnits = isGlobalAdmin ? null : await catalogService.GetUnitSubtreeIdsAsync(actorUnitId, ct);
        if (allowedUnits is not null && !allowedUnits.Contains(tr.FromUnitId) && !allowedUnits.Contains(tr.ToUnitId))
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền chỉnh sửa biên bản điều chuyển của đơn vị khác.", 403);
        if (tr.Scope != TransferScope.INTRA_UNIT)
            throw new DomainException("TRANSFER_SCOPE_MISMATCH", "Chỉ được thêm tài sản vào biên bản điều chuyển nội bộ.", 422);
        if (tr.IsLocked)
            throw new DomainException("MINUTE_LOCKED", "Biên bản đã khóa cập nhật, không thể thêm tài sản.", 422);

        await ValidateTargetLocationAndUserAsync(req.ToLocationId, req.ToAssignedUserId, ct);

        var existingIds = tr.Items.Select(i => i.AssetId).ToHashSet();
        var toAddIds = (req.AssetIds ?? []).Distinct().Where(id => !existingIds.Contains(id)).ToList();
        if (toAddIds.Count == 0)
            return await GetTransferDtoAsync(transferId, ct);

        var assets = await db.Assets.Where(a => toAddIds.Contains(a.Id)).ToListAsync(ct);
        if (assets.Count != toAddIds.Count)
            throw new DomainException("ASSET_NOT_FOUND", "Một hoặc nhiều tài sản được chọn không tồn tại.", 404);
        foreach (var a in assets)
        {
            if (a.IsStateSecret && !canSeeStateSecret)
                throw new DomainException("ASSET_NOT_FOUND", "Một hoặc nhiều tài sản được chọn không tồn tại.", 404);
            a.EnsureTransferable();
            if (a.ManagingUnitId != tr.ToUnitId)
                throw new DomainException("TRANSFER_SCOPE_MISMATCH", $"Tài sản {a.AssetCode} không thuộc đơn vị của biên bản.", 422);
            if (allowedUnits is not null && !allowedUnits.Contains(a.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", $"Tài sản {a.AssetCode} không thuộc đơn vị bạn.", 403);
        }

        await db.ExecuteInTransactionAsync(async token =>
        {
            foreach (var a in assets)
            {
                db.Add(new TransferMinuteItem
                {
                    TransferRequestId = tr.Id,
                    AssetId = a.Id,
                    FromLocationId = a.CurrentLocationId,
                    ToLocationId = tr.IsUserAssignment ? a.CurrentLocationId : (req.ToLocationId ?? tr.ToLocationId ?? a.CurrentLocationId),
                    ToAssignedUserId = req.ToAssignedUserId ?? tr.ToAssignedUserId
                });
                if (!tr.IsUserAssignment && (req.ToLocationId ?? tr.ToLocationId).HasValue)
                    a.CurrentLocationId = (req.ToLocationId ?? tr.ToLocationId)!.Value;
                if ((req.ToAssignedUserId ?? tr.ToAssignedUserId).HasValue)
                    a.AssignedUserId = (req.ToAssignedUserId ?? tr.ToAssignedUserId)!.Value;
                a.UpdatedAt = DateTimeOffset.UtcNow;
            }
            audit.StageLog("TransferRequest", tr.Id, "ADD_MINUTE_ITEMS", actorId, after: new { AddedCount = assets.Count }, documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(transferId, ct);
    }

    public async Task<TransferRequestDto> RemoveMinuteItemAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid transferId, Guid itemId,
        bool canCreateInterUnit = true, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        if (tr.Scope == TransferScope.INTER_UNIT && !canCreateInterUnit)
            throw new DomainException("INTER_UNIT_FORBIDDEN", "Cán bộ/KTV không có quyền chỉnh sửa biên bản điều chuyển liên đơn vị.", 403);
        if (!isGlobalAdmin && tr.FromUnitId != actorUnitId && tr.ToUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền chỉnh sửa biên bản điều chuyển của đơn vị khác.", 403);
        if (tr.IsLocked)
            throw new DomainException("MINUTE_LOCKED", "Biên bản đã khóa cập nhật, không thể xóa tài sản.", 422);
        if (tr.Items.Count <= 1)
            throw new DomainException("MINUTE_LAST_ITEM_REQUIRED", "Biên bản phải có ít nhất 01 tài sản, không thể xóa mục cuối cùng.", 422);

        var item = tr.Items.FirstOrDefault(i => i.Id == itemId)
            ?? throw new DomainException("ITEM_NOT_FOUND", "Không tìm thấy tài sản trong biên bản.", 404);

        await db.ExecuteInTransactionAsync(async token =>
        {
            var remainingFirst = tr.Items.FirstOrDefault(i => i.Id != itemId);
            if (remainingFirst is not null && tr.AssetId == item.AssetId)
                tr.AssetId = remainingFirst.AssetId;
            tr.UpdatedAt = DateTimeOffset.UtcNow;

            db.Remove(item);
            audit.StageLog("TransferRequest", tr.Id, "REMOVE_MINUTE_ITEM", actorId, before: new { item.AssetId }, documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(transferId, ct);
    }

    public async Task<TransferRequestDto> SetMinuteLockAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid transferId, bool isLocked, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests.FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        if (!isGlobalAdmin && tr.FromUnitId != actorUnitId && tr.ToUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền khóa/mở khóa biên bản của đơn vị khác.", 403);

        await db.ExecuteInTransactionAsync(async token =>
        {
            tr.IsLocked = isLocked;
            tr.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("TransferRequest", tr.Id, isLocked ? "LOCK_MINUTE" : "UNLOCK_MINUTE", actorId, after: new { tr.IsLocked }, documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(transferId, ct);
    }

    public async Task<TransferRequestDto> AttachSignedMinuteAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid transferId, string fileName, string storedPath,
        bool canCreateInterUnit = true, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản điều chuyển.", 404);
        if (tr.Scope == TransferScope.INTER_UNIT && !canCreateInterUnit)
            throw new DomainException("INTER_UNIT_FORBIDDEN", "Cán bộ/KTV không có quyền đính kèm file biên bản điều chuyển liên đơn vị.", 403);
        if (!isGlobalAdmin && tr.FromUnitId != actorUnitId && tr.ToUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền tải lên biên bản của đơn vị khác.", 403);
        if (tr.IsLocked)
            throw new DomainException("MINUTE_LOCKED", "Biên bản đã khóa cập nhật, không thể thay thế file đã ký.", 422);

        var oldPath = tr.SignedMinuteFilePath;
        await db.ExecuteInTransactionAsync(async token =>
        {
            tr.SignedMinuteFileName = fileName;
            tr.SignedMinuteFilePath = storedPath;
            tr.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("TransferRequest", tr.Id, "UPLOAD_SIGNED_MINUTE", actorId, after: new { fileName }, documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        if (!string.IsNullOrWhiteSpace(oldPath) && !string.Equals(oldPath, storedPath, StringComparison.OrdinalIgnoreCase) && File.Exists(oldPath))
            try { File.Delete(oldPath); } catch { /* ignore cleanup errors */ }

        return await GetTransferDtoAsync(transferId, ct);
    }

    public async Task<(string FileName, string FilePath)> GetSignedMinuteFileAsync(
        Guid actorUnitId, bool canReadAll, bool canSeeStateSecret, Guid transferId, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản.", 404);
        if (!canReadAll)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(actorUnitId, ct);
            if (!subtree.Contains(tr.FromUnitId) && !subtree.Contains(tr.ToUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền tải biên bản của đơn vị khác.", 403);
        }
        if (string.IsNullOrWhiteSpace(tr.SignedMinuteFilePath) || !File.Exists(tr.SignedMinuteFilePath))
            throw new DomainException("MINUTE_FILE_NOT_FOUND", "Biên bản chưa có file đính kèm đã ký.", 404);
        return (tr.SignedMinuteFileName ?? "bien-ban.pdf", tr.SignedMinuteFilePath);
    }

    public async Task<TransferRequestDto> RemoveSignedMinuteAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid transferId,
        bool canCreateInterUnit = true, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy biên bản.", 404);
        if (tr.Scope == TransferScope.INTER_UNIT && !canCreateInterUnit)
            throw new DomainException("INTER_UNIT_FORBIDDEN", "Cán bộ/KTV không có quyền xóa file biên bản điều chuyển liên đơn vị.", 403);
        if (!isGlobalAdmin && tr.FromUnitId != actorUnitId && tr.ToUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xóa file biên bản của đơn vị khác.", 403);
        if (tr.IsLocked)
            throw new DomainException("MINUTE_LOCKED", "Biên bản đã khóa cập nhật, không thể xóa file đã ký.", 422);

        var oldPath = tr.SignedMinuteFilePath;
        await db.ExecuteInTransactionAsync(async token =>
        {
            tr.SignedMinuteFileName = null;
            tr.SignedMinuteFilePath = null;
            tr.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("TransferRequest", tr.Id, "DELETE_SIGNED_MINUTE", actorId, documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        if (!string.IsNullOrWhiteSpace(oldPath) && File.Exists(oldPath))
            try { File.Delete(oldPath); } catch { /* ignore */ }

        return await GetTransferDtoAsync(transferId, ct);
    }

    public async Task<List<UnitAssetManagerDto>> ListUnitAssetManagersAsync(Guid? unitId, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var query = db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .Where(u => u.IsActive && u.UserRoles.Any(r =>
                (r.RoleCode == SystemRole.UNIT_MANAGER || r.RoleCode == SystemRole.ASSET_TECHNICIAN || r.RoleCode == SystemRole.INFRA_IT_ADMIN || r.RoleCode == SystemRole.LAB_COORD) &&
                (!r.ValidFrom.HasValue || r.ValidFrom.Value <= now) &&
                (!r.ValidTo.HasValue || r.ValidTo.Value >= now)));

        if (unitId.HasValue)
            query = query.Where(u => u.UnitId == unitId.Value);

        var users = await query.OrderBy(u => u.Unit.Name).ThenBy(u => u.FullName).ToListAsync(ct);
        var preferredOrder = new[] { SystemRole.UNIT_MANAGER, SystemRole.ASSET_TECHNICIAN, SystemRole.LAB_COORD, SystemRole.INFRA_IT_ADMIN };
        return users.Select(u =>
        {
            var validRoles = u.UserRoles.Where(r => r.IsCurrentlyValid(now)).Select(r => r.RoleCode).ToList();
            var role = preferredOrder.FirstOrDefault(p => validRoles.Contains(p));
            var roleStr = role != default ? role.ToString() : (validRoles.FirstOrDefault().ToString());
            return new UnitAssetManagerDto(u.Id, u.EmployeeCode, u.FullName, u.Email, u.Unit.Name, roleStr);
        }).ToList();
    }

    public async Task<List<AssignableUserDto>> ListAssignableUsersAsync(Guid? unitId, CancellationToken ct = default)
    {
        var query = db.Users
            .Include(u => u.Unit)
            .Where(u => u.IsActive);

        if (unitId.HasValue)
            query = query.Where(u => u.UnitId == unitId.Value);

        return await query
            .OrderBy(u => u.Unit.Name)
            .ThenBy(u => u.FullName)
            .Select(u => new AssignableUserDto(u.Id, u.EmployeeCode, u.FullName, u.UnitId, u.Unit.Name))
            .ToListAsync(ct);
    }

    public async Task<TransferRequestDto> CreateTransferAsync(
        Guid actorId, Guid actorUnitId, bool isHtAdmin, CreateTransferRequest req,
        bool canCreateInterUnit = true, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        if (req.Scope == TransferScope.INTER_UNIT && !canCreateInterUnit)
            throw new DomainException("INTER_UNIT_FORBIDDEN",
                "Cán bộ/KTV chỉ được lập phiếu điều chuyển nội bộ trong đơn vị. Điều chuyển liên đơn vị cần Trưởng đơn vị hoặc Phòng HT&CNTT đề xuất.", 403);

        if (req.PaymentAmount != 0m)
            throw new DomainException("BR_05_NO_TRANSFER_PAYMENT",
                "Không được thực hiện thanh toán giá trị tài sản khi điều chuyển tài sản công (Điều 26.4 QĐ 686).", 422);

        var asset = await catalogService.QueryAssetsWithIncludes().FirstOrDefaultAsync(a => a.Id == req.AssetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        asset.EnsureTransferable(); // BR-05 chặn nếu IsUnderLeaseOrJv == true

        var toUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.ToUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị đích.", 404);

        if (!isHtAdmin)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(actorUnitId, ct);
            if (!subtree.Contains(asset.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Chỉ được lập phiếu điều chuyển cho tài sản thuộc đơn vị mình.", 403);
        }

        if (req.Scope == TransferScope.INTRA_UNIT)
        {
            if (asset.ManagingUnitId != toUnit.Id)
                throw new DomainException("TRANSFER_SCOPE_MISMATCH", "Điều chuyển nội bộ chỉ thực hiện trong cùng 1 đơn vị.", 400);
        }
        else if (req.Scope == TransferScope.INTER_UNIT)
        {
            if (asset.ManagingUnitId == toUnit.Id)
                throw new DomainException("TRANSFER_SCOPE_MISMATCH", "Điều chuyển liên đơn vị yêu cầu đơn vị đích khác với đơn vị đang quản lý.", 400);
        }

        await ValidateTargetLocationAndUserAsync(req.ToLocationId, req.ToAssignedUserId, ct);

        var requestNo = $"DC-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";
        var entity = new TransferRequest
        {
            RequestNo = requestNo,
            AssetId = asset.Id,
            Scope = req.Scope,
            FromUnitId = asset.ManagingUnitId,
            ToUnitId = toUnit.Id,
            FromLocationId = asset.CurrentLocationId,
            ToLocationId = req.ToLocationId,
            ToAssignedUserId = req.ToAssignedUserId,
            Reason = req.Reason.Trim(),
            PaymentAmount = 0m,
            RequestedById = actorId,
            Status = req.Scope == TransferScope.INTRA_UNIT ? WorkflowStatus.COMPLETED : WorkflowStatus.PENDING_APPROVAL
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            if (req.Scope == TransferScope.INTRA_UNIT)
            {
                // WF-04A: Trưởng đơn vị hoàn tất ngay + tự động thông báo Phòng HT&CNTT & Phòng Tài chính (Điều 26.3)
                entity.ApprovedById = actorId;
                entity.CompletedAt = DateTimeOffset.UtcNow;
                asset.CurrentLocationId = req.ToLocationId ?? asset.CurrentLocationId;
                asset.AssignedUserId = req.ToAssignedUserId ?? asset.AssignedUserId;
                asset.UpdatedAt = DateTimeOffset.UtcNow;

                var notifyRecipients = await db.Users
                    .Where(u => u.IsActive && u.Id != actorId && (
                        u.UserRoles.Any(ur => ur.RoleCode == SystemRole.INFRA_IT_ADMIN || ur.RoleCode == SystemRole.FINANCE_STAFF) ||
                        (u.UnitId == asset.ManagingUnitId && u.UserRoles.Any(ur => ur.RoleCode == SystemRole.UNIT_MANAGER))))
                    .Select(u => u.Id).Distinct().ToListAsync(token);

                foreach (var uid in notifyRecipients)
                {
                    db.Add(new Notification
                    {
                        RecipientUserId = uid,
                        Category = "INTRA_UNIT_TRANSFER",
                        Title = $"Thông báo điều chuyển nội bộ ({requestNo})",
                        Message = $"Đơn vị {asset.ManagingUnit.Name} đã điều chuyển nội bộ tài sản {asset.AssetCode} ({asset.Name}) theo Điều 26.3 QĐ 686."
                    });
                }
            }

            db.Add(entity);
            audit.StageLog("TransferRequest", entity.Id,
                req.Scope == TransferScope.INTRA_UNIT ? "INTRA_UNIT_TRANSFER_COMPLETED" : "INTER_UNIT_TRANSFER_REQUESTED",
                actorId,
                after: new { entity.RequestNo, asset.AssetCode, entity.Scope, FromUnit = asset.ManagingUnit.Code, ToUnit = toUnit.Code },
                documentRefNo: entity.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(entity.Id, ct);
    }

    /// <summary>
    /// WF-04B Bước 2: Hiệu trưởng HOẶC Phó Hiệu trưởng được ủy quyền hợp lệ (BR-16) phê duyệt điều chuyển liên đơn vị.
    /// </summary>
    public async Task<TransferRequestDto> ApproveInterUnitTransferAsync(
        Guid actorId, bool isRector, Guid transferId, CancellationToken ct = default)
    {
        Guid? delegatorId = null;
        if (!isRector)
        {
            delegatorId = await delegationService.ResolveDelegatorForApprovalAsync(actorId, "TRANSFER", ct);
            if (!delegatorId.HasValue)
                throw new DomainException("BR_16_APPROVAL_FORBIDDEN",
                    "Chỉ Hiệu trưởng hoặc Phó Hiệu trưởng có ủy quyền hợp lệ phạm vi TRANSFER mới được phê duyệt.", 403);
        }

        var tr = await db.TransferRequests.Include(t => t.Asset).FirstOrDefaultAsync(t => t.Id == transferId, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);

        if (tr.Status != WorkflowStatus.PENDING_APPROVAL)
            throw new DomainException("INVALID_WORKFLOW_STATE", "Phiếu không ở trạng thái chờ phê duyệt.", 422);

        tr.Asset.EnsureTransferable();

        await db.ExecuteInTransactionAsync(async token =>
        {
            tr.Status = WorkflowStatus.APPROVED;
            tr.ApprovedById = actorId;
            tr.ActedAsDelegateForId = delegatorId;
            tr.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("TransferRequest", tr.Id, "APPROVE_INTER_UNIT_TRANSFER", actorId,
                after: new { tr.RequestNo, Status = "APPROVED", ActedAsDelegateFor = delegatorId },
                actedAsDelegateForId: delegatorId,
                documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(tr.Id, ct);
    }

    /// <summary>
    /// WF-04B Bước 3 (BR-03 - Điều 16.2): Phòng HT&CNTT xác nhận bàn giao -> DB Transaction chuyển chủ sở hữu.
    /// </summary>
    public async Task<TransferRequestDto> ConfirmInterUnitHandoverAsync(Guid htAdminId, Guid transferId, CancellationToken ct = default)
    {
        var sem = TransferLocks.GetOrAdd(transferId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var tr = await db.TransferRequests
                .Include(t => t.Asset)
                .Include(t => t.FromUnit)
                .Include(t => t.ToUnit)
                .FirstOrDefaultAsync(t => t.Id == transferId, ct)
                ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);

            if (tr.Status != WorkflowStatus.APPROVED)
                throw new DomainException("BR_03_NOT_APPROVED", "Chỉ xác nhận bàn giao sau khi Hiệu trưởng/PHT đã phê duyệt.", 422);

            tr.Asset.EnsureTransferable();

            await db.ExecuteInTransactionAsync(async token =>
            {
                var before = new { ManagingUnit = tr.FromUnit.Code, LocationId = tr.Asset.CurrentLocationId, Status = tr.Asset.Status.ToString() };

                tr.Asset.ManagingUnitId = tr.ToUnitId;
                tr.Asset.Status = AssetStatus.IN_USE;
                if (tr.ToLocationId.HasValue)
                {
                    tr.Asset.HomeLocationId = tr.ToLocationId.Value;
                    tr.Asset.CurrentLocationId = tr.ToLocationId.Value;
                }
                tr.Asset.AssignedUserId = tr.ToAssignedUserId;
                tr.Asset.OperatorUserId = null;
                tr.Asset.UpdatedAt = DateTimeOffset.UtcNow;

                tr.Status = WorkflowStatus.COMPLETED;
                tr.ConfirmedByHtId = htAdminId;
                tr.CompletedAt = DateTimeOffset.UtcNow;
                tr.UpdatedAt = DateTimeOffset.UtcNow;

                audit.StageLog("Asset", tr.AssetId, "INTER_UNIT_TRANSFER_COMPLETED", htAdminId,
                    before: before,
                    after: new { ManagingUnit = tr.ToUnit.Code, LocationId = tr.Asset.CurrentLocationId, Status = "IN_USE" },
                    documentRefNo: tr.RequestNo);
                await db.SaveChangesAsync(token);
            }, ct);

            return await GetTransferDtoAsync(tr.Id, ct);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<TransferRequestDto> GetTransferDetailAsync(
        Guid id, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var t = await db.TransferRequests
            .Include(x => x.Asset).Include(x => x.FromUnit).Include(x => x.ToUnit)
            .Include(x => x.FromLocation).Include(x => x.ToLocation).Include(x => x.RequestedBy)
            .Include(x => x.Items).ThenInclude(i => i.Asset)
            .Include(x => x.Items).ThenInclude(i => i.FromLocation)
            .Include(x => x.Items).ThenInclude(i => i.ToLocation)
            .Include(x => x.Items).ThenInclude(i => i.ToAssignedUser)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(t))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(t.FromUnitId) && !subtree.Contains(t.ToUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem phiếu điều chuyển của đơn vị khác.", 403);
        }
        return MapTransfer(t);
    }

    public async Task<TransferRequestDto> UpdateTransferAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid id, UpdateTransferRequest req,
        bool canCreateInterUnit = true, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);
        if (tr.Scope == TransferScope.INTER_UNIT && !canCreateInterUnit)
            throw new DomainException("INTER_UNIT_FORBIDDEN", "Cán bộ/KTV không có quyền sửa phiếu điều chuyển liên đơn vị.", 403);
        if (!isGlobalAdmin)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(actorUnitId, ct);
            if (!subtree.Contains(tr.FromUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền sửa phiếu điều chuyển của đơn vị khác.", 403);
        }
        if (tr.IsLocked)
            throw new DomainException("MINUTE_LOCKED", "Biên bản đã khóa cập nhật, không thể chỉnh sửa.", 422);
        if (tr.Status != WorkflowStatus.PENDING_APPROVAL)
            throw new DomainException("TRANSFER_LOCKED", "Chỉ được sửa phiếu điều chuyển đang ở trạng thái Chờ phê duyệt.", 422);

        var toUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.ToUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị đích.", 404);
        if (tr.Scope == TransferScope.INTER_UNIT && tr.FromUnitId == toUnit.Id)
            throw new DomainException("TRANSFER_SCOPE_MISMATCH", "Điều chuyển liên đơn vị yêu cầu đơn vị đích khác với đơn vị nguồn.", 400);

        await ValidateTargetLocationAndUserAsync(req.ToLocationId, req.ToAssignedUserId, ct);

        var before = new { tr.ToUnitId, tr.ToLocationId, tr.Reason };
        await db.ExecuteInTransactionAsync(async token =>
        {
            tr.ToUnitId = toUnit.Id;
            tr.ToLocationId = req.ToLocationId;
            tr.ToAssignedUserId = req.ToAssignedUserId;
            tr.Reason = req.Reason.Trim();
            tr.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("TransferRequest", tr.Id, "UPDATE_TRANSFER", actorId,
                before: before, after: new { ToUnit = toUnit.Code, tr.ToLocationId, tr.Reason }, documentRefNo: tr.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetTransferDtoAsync(tr.Id, ct);
    }

    public async Task DeleteTransferAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid id,
        bool canCreateInterUnit = true, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var tr = await db.TransferRequests
            .Include(t => t.Asset)
            .Include(t => t.Items).ThenInclude(i => i.Asset)
            .FirstOrDefaultAsync(t => t.Id == id, ct)
            ?? throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);
        if (!canSeeStateSecret && HasStateSecretAsset(tr))
            throw new DomainException("TRANSFER_NOT_FOUND", "Không tìm thấy phiếu điều chuyển.", 404);
        if (tr.Scope == TransferScope.INTER_UNIT && !canCreateInterUnit)
            throw new DomainException("INTER_UNIT_FORBIDDEN", "Cán bộ/KTV không có quyền xóa phiếu điều chuyển liên đơn vị.", 403);
        if (!isGlobalAdmin)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(actorUnitId, ct);
            if (!subtree.Contains(tr.FromUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xóa phiếu điều chuyển của đơn vị khác.", 403);
        }
        if (tr.IsLocked)
            throw new DomainException("MINUTE_LOCKED", "Biên bản đã khóa cập nhật, không thể xóa.", 422);
        if (tr.Status is WorkflowStatus.COMPLETED or WorkflowStatus.APPROVED)
            throw new DomainException("TRANSFER_DELETE_FORBIDDEN", "Không thể xóa phiếu điều chuyển đã phê duyệt hoặc đã hoàn tất bàn giao.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("TransferRequest", tr.Id, "DELETE_TRANSFER", actorId,
                before: new { tr.RequestNo, tr.AssetId, tr.Status }, documentRefNo: tr.RequestNo);
            db.Remove(tr);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    /// <summary>
    /// WF-06 (Điều 27, 28, 29, 31): Đề xuất, phê duyệt (phân cấp 500tr BR-06) & hoàn tất Thanh lý/Bán/Tiêu hủy (vật tư thu hồi BR-08).
    /// </summary>
    public async Task<List<DisposalRequestDto>> ListDisposalsAsync(
        Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = db.DisposalRequests
            .Include(d => d.Asset)
            .Include(d => d.RequestedBy)
            .AsQueryable();

        if (!canSeeStateSecret)
            query = query.Where(d => !d.Asset.IsStateSecret);

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(d => subtree.Contains(d.Asset.ManagingUnitId));
        }

        var list = await query.OrderByDescending(d => d.CreatedAt).ToListAsync(ct);
        return list.Select(MapDisposal).ToList();
    }

    public async Task<DisposalRequestDto> CreateDisposalAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, CreateDisposalRequest req, CancellationToken ct = default)
    {
        var asset = await catalogService.QueryAssetsWithIncludes().FirstOrDefaultAsync(a => a.Id == req.AssetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (!isGlobalAdmin && asset.ManagingUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Trưởng đơn vị chỉ được lập đề nghị thanh lý cho tài sản thuộc đơn vị mình.", 403);

        if (asset.Status is AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)
            throw new DomainException("ASSET_ALREADY_DISPOSED", "Tài sản này đã được thanh lý/tiêu hủy/ghi giảm trước đó.", 422);

        if (asset.Status == AssetStatus.PENDING_DISPOSAL)
            throw new DomainException("ASSET_ALREADY_PENDING_DISPOSAL", "Tài sản này đang có hồ sơ đề nghị thanh lý chờ xử lý.", 422);

        var hasActiveDisposal = await db.DisposalRequests.AnyAsync(
            d => d.AssetId == asset.Id
                 && d.Status != WorkflowStatus.REJECTED
                 && d.Status != WorkflowStatus.CANCELLED
                 && d.Status != WorkflowStatus.COMPLETED,
            ct);
        if (hasActiveDisposal)
            throw new DomainException("ASSET_ALREADY_PENDING_DISPOSAL", "Tài sản này đã có hồ sơ đề nghị thanh lý đang xử lý.", 422);

        if (asset.IsUnderLeaseOrJv)
            throw new DomainException("ASSET_UNDER_LEASE", "Không thể thanh lý tài sản đang trong thời hạn cho thuê/liên kết.", 422);

        // BR-06 (Điều 28.3): Nhà làm việc / Công trình >= 500 triệu -> Trình Bộ trưởng Bộ GD&ĐT
        var requiresMoet = asset.RequiresMoetApprovalForDisposal(asset.Model.Category.IsBuildingOrFacility);
        var reqNo = $"TL-{DateTime.UtcNow:yyyyMMdd}-{Random.Shared.Next(1000, 9999)}";

        var entity = new DisposalRequest
        {
            RequestNo = reqNo,
            AssetId = asset.Id,
            Method = req.Method,
            DestroyTechnique = req.Method == DisposalMethod.DESTROY_CONFIDENTIAL ? req.DestroyTechnique : DestroyTechnique.NONE,
            Reason = req.Reason.Trim(),
            RequiresMoetApproval = requiresMoet,
            Status = requiresMoet ? WorkflowStatus.PENDING_MOET_APPROVAL : WorkflowStatus.PENDING_APPROVAL,
            RequestedById = actorId
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            asset.Status = AssetStatus.PENDING_DISPOSAL;
            asset.UpdatedAt = DateTimeOffset.UtcNow;
            db.Add(entity);
            audit.StageLog("DisposalRequest", entity.Id, "CREATE_DISPOSAL_REQUEST", actorId,
                after: new { entity.RequestNo, asset.AssetCode, asset.OriginalCost, requiresMoet, entity.Status },
                documentRefNo: entity.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetDisposalDtoAsync(entity.Id, ct);
    }

    public async Task<DisposalRequestDto> ApproveDisposalAsync(
        Guid actorId, bool isRector, Guid disposalId, ApproveDisposalRequest req, CancellationToken ct = default)
    {
        Guid? delegatorId = null;
        if (!isRector)
        {
            delegatorId = await delegationService.ResolveDelegatorForApprovalAsync(actorId, "DISPOSAL", ct);
            if (!delegatorId.HasValue)
                throw new DomainException("BR_16_APPROVAL_FORBIDDEN", "Chỉ Hiệu trưởng hoặc PHT được ủy quyền mới được duyệt hồ sơ thanh lý.", 403);
        }

        var sem = DisposalLocks.GetOrAdd(disposalId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var d = await db.DisposalRequests.FirstOrDefaultAsync(x => x.Id == disposalId, ct)
                ?? throw new DomainException("DISPOSAL_NOT_FOUND", "Không tìm thấy hồ sơ thanh lý.", 404);

            if (d.Status != WorkflowStatus.PENDING_APPROVAL && d.Status != WorkflowStatus.PENDING_MOET_APPROVAL)
                throw new DomainException("INVALID_WORKFLOW_STATE", "Hồ sơ không ở trạng thái chờ phê duyệt.", 422);

            if (d.RequiresMoetApproval && string.IsNullOrWhiteSpace(req.DecisionRefNo))
                throw new DomainException("BR_06_MOET_DECISION_REQUIRED",
                    "Tài sản nguyên giá >= 500 triệu (Điều 28.3.a): Bắt buộc nhập Số Quyết định phê duyệt của Bộ trưởng Bộ GD&ĐT.", 422);

            await db.ExecuteInTransactionAsync(async token =>
            {
                d.Status = WorkflowStatus.APPROVED;
                d.ApprovedById = actorId;
                d.ActedAsDelegateForId = delegatorId;
                d.DecisionRefNo = req.DecisionRefNo?.Trim() ?? d.RequestNo;
                d.UpdatedAt = DateTimeOffset.UtcNow;

                audit.StageLog("DisposalRequest", d.Id, "APPROVE_DISPOSAL", actorId,
                    after: new { d.RequestNo, d.RequiresMoetApproval, d.DecisionRefNo },
                    actedAsDelegateForId: delegatorId,
                    documentRefNo: d.DecisionRefNo);
                await db.SaveChangesAsync(token);
            }, ct);

            return await GetDisposalDtoAsync(d.Id, ct);
        }
        finally
        {
            sem.Release();
        }
    }

    private const decimal MaxMonetaryAmount = 10_000_000_000_000_000m;

    public async Task<DisposalRequestDto> CompleteDisposalAsync(
        Guid actorId, Guid disposalId, CompleteDisposalRequest req, CancellationToken ct = default)
    {
        if (req.ProceedsAmount < 0 || req.ProceedsAmount >= MaxMonetaryAmount ||
            req.ExpenseAmount < 0 || req.ExpenseAmount >= MaxMonetaryAmount ||
            (req.SalvagedEstimatedValue.HasValue && (req.SalvagedEstimatedValue.Value < 0 || req.SalvagedEstimatedValue.Value >= MaxMonetaryAmount)))
            throw new DomainException("INVALID_DISPOSAL_AMOUNTS", "Số tiền thu, chi phí xử lý và giá trị vật tư thu hồi phải từ 0 đến dưới 10^16.", 400);

        var sem = DisposalLocks.GetOrAdd(disposalId, _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(ct);
        try
        {
            var d = await db.DisposalRequests
                .Include(x => x.Asset).ThenInclude(a => a.Model)
                .FirstOrDefaultAsync(x => x.Id == disposalId, ct)
                ?? throw new DomainException("DISPOSAL_NOT_FOUND", "Không tìm thấy hồ sơ thanh lý.", 404);

            if (d.Status != WorkflowStatus.APPROVED)
                throw new DomainException("DISPOSAL_NOT_APPROVED", "Chỉ hoàn tất xử lý sau khi hồ sơ đã được phê duyệt.", 422);

            string? salvCode = null;
            if (req.CreateSalvagedAsset && d.Method == DisposalMethod.DEMOLISH_DESTROY)
            {
                salvCode = string.IsNullOrWhiteSpace(req.SalvagedAssetCode)
                    ? $"TH-{d.Asset.AssetCode}"
                    : req.SalvagedAssetCode.Trim().ToUpperInvariant();
                var salvCandidates = await db.Assets
                    .Where(a => a.AssetCode.Length == salvCode.Length)
                    .Select(a => a.AssetCode)
                    .ToListAsync(ct);
                if (salvCandidates.Any(c => string.Equals(c, salvCode, StringComparison.OrdinalIgnoreCase)))
                    throw new DomainException("DUPLICATE_SALVAGED_ASSET_CODE", $"Mã vật tư thu hồi '{salvCode}' đã tồn tại trên hệ thống.", 409);
            }

            var finalAssetStatus = d.Method == DisposalMethod.DESTROY_CONFIDENTIAL
                ? AssetStatus.DESTROYED
                : AssetStatus.LIQUIDATED;

            // Điều 31.2: Nếu thu không đủ bù chi phí thì ghi nhận phần chi bù từ nguồn kinh phí Trường
            var netSupplement = Math.Max(0m, req.ExpenseAmount - req.ProceedsAmount);

            await db.ExecuteInTransactionAsync(async token =>
            {
                d.ProceedsAmount = req.ProceedsAmount;
                d.ExpenseAmount = req.ExpenseAmount;
                d.NetSupplementAmount = netSupplement;
                d.Status = WorkflowStatus.COMPLETED;
                d.CompletedAt = DateTimeOffset.UtcNow;

                d.Asset.Status = finalAssetStatus;
                d.Asset.RemainingValue = 0;
                d.Asset.UpdatedAt = DateTimeOffset.UtcNow;

                // BR-08 (Điều 28.2.a): Sinh bản ghi vật tư thu hồi còn dùng được sau phá dỡ
                if (salvCode is not null)
                {
                    var htUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Code == "P_HTCNTT", token);
                    var warehouse = await db.Locations.FirstOrDefaultAsync(l => l.LocationType == LocationType.WAREHOUSE, token);
                    var salvVal = req.SalvagedEstimatedValue ?? 0m;

                    var salvaged = new Asset
                    {
                        AssetCode = salvCode,
                        QrCode = $"NTU-QR-{salvCode}",
                        Name = string.IsNullOrWhiteSpace(req.SalvagedAssetName) ? $"Vật tư thu hồi từ {d.Asset.Name}" : req.SalvagedAssetName.Trim(),
                        ModelId = d.Asset.ModelId,
                        AssetClass = AssetClass.TANGIBLE,
                        Status = AssetStatus.IN_STOCK,
                        FundingSource = FundingSource.STATE_ASSIGNED,
                        UsagePurpose = UsagePurpose.DIRECT_MISSION,
                        ManagingUnitId = htUnit?.Id ?? d.Asset.ManagingUnitId,
                        HomeLocationId = warehouse?.Id,
                        CurrentLocationId = warehouse?.Id,
                        OriginalCost = salvVal,
                        RemainingValue = salvVal,
                        IsPendingAccountingValuation = salvVal == 0
                    };
                    db.Add(salvaged);
                    d.SalvagedAssetId = salvaged.Id;
                }

                audit.StageLog("DisposalRequest", d.Id, "COMPLETE_DISPOSAL", actorId,
                    after: new { d.RequestNo, FinalAssetStatus = finalAssetStatus.ToString(), d.ProceedsAmount, d.ExpenseAmount, d.NetSupplementAmount, d.SalvagedAssetId },
                    documentRefNo: d.DecisionRefNo);
                await db.SaveChangesAsync(token);
            }, ct);

            return await GetDisposalDtoAsync(d.Id, ct);
        }
        finally
        {
            sem.Release();
        }
    }

    public async Task<DisposalRequestDto> GetDisposalDetailAsync(
        Guid id, Guid? restrictUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var d = await db.DisposalRequests.Include(x => x.Asset).Include(x => x.RequestedBy)
            .FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("DISPOSAL_NOT_FOUND", "Không tìm thấy hồ sơ thanh lý.", 404);
        if (!canSeeStateSecret && d.Asset.IsStateSecret)
            throw new DomainException("DISPOSAL_NOT_FOUND", "Không tìm thấy hồ sơ thanh lý.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(d.Asset.ManagingUnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem hồ sơ thanh lý của đơn vị khác.", 403);
        }
        return MapDisposal(d);
    }

    public async Task<DisposalRequestDto> UpdateDisposalAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid id, UpdateDisposalRequest req, CancellationToken ct = default)
    {
        var d = await db.DisposalRequests.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("DISPOSAL_NOT_FOUND", "Không tìm thấy hồ sơ thanh lý.", 404);
        if (!isGlobalAdmin && d.Asset.ManagingUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền sửa hồ sơ thanh lý của đơn vị khác.", 403);
        if (d.Status is not (WorkflowStatus.PENDING_APPROVAL or WorkflowStatus.PENDING_MOET_APPROVAL))
            throw new DomainException("DISPOSAL_LOCKED", "Chỉ được sửa hồ sơ thanh lý khi đang chờ phê duyệt.", 422);

        var before = new { d.Method, d.DestroyTechnique, d.Reason };
        await db.ExecuteInTransactionAsync(async token =>
        {
            d.Method = req.Method;
            d.DestroyTechnique = req.Method == DisposalMethod.DESTROY_CONFIDENTIAL ? req.DestroyTechnique : DestroyTechnique.NONE;
            d.Reason = req.Reason.Trim();
            d.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("DisposalRequest", d.Id, "UPDATE_DISPOSAL", actorId,
                before: before, after: new { d.Method, d.DestroyTechnique, d.Reason }, documentRefNo: d.RequestNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return await GetDisposalDtoAsync(d.Id, ct);
    }

    public async Task DeleteDisposalAsync(Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid id, CancellationToken ct = default)
    {
        var d = await db.DisposalRequests.Include(x => x.Asset).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("DISPOSAL_NOT_FOUND", "Không tìm thấy hồ sơ thanh lý.", 404);
        if (!isGlobalAdmin && d.Asset.ManagingUnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xóa hồ sơ thanh lý của đơn vị khác.", 403);
        if (d.Status is WorkflowStatus.APPROVED or WorkflowStatus.COMPLETED)
            throw new DomainException("DISPOSAL_DELETE_FORBIDDEN", "Không thể xóa hồ sơ thanh lý đã được phê duyệt hoặc hoàn tất.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            if (d.Asset.Status == AssetStatus.PENDING_DISPOSAL)
            {
                d.Asset.Status = d.Asset.AssignedUserId.HasValue || d.Asset.PutInUseDate.HasValue
                    ? AssetStatus.IN_USE
                    : AssetStatus.IN_STOCK;
                d.Asset.UpdatedAt = DateTimeOffset.UtcNow;
            }
            audit.StageLog("DisposalRequest", d.Id, "DELETE_DISPOSAL", actorId,
                before: new { d.RequestNo, d.AssetId, d.Status }, documentRefNo: d.RequestNo);
            db.Remove(d);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    /// <summary>
    /// WF-10 (Điều 34.1): Tái cơ cấu đơn vị (sáp nhập / chia tách / giải thể) — Bulk Handover toàn bộ tài sản trong 1 DB Transaction.
    /// </summary>
    public async Task<RestructureUnitResult> RestructureUnitAsync(Guid actorId, RestructureUnitRequest req, CancellationToken ct = default)
    {
        if (req.SourceUnitId == req.TargetUnitId)
            throw new DomainException("INVALID_UNITS", "Đơn vị nguồn và đơn vị đích không được trùng nhau.", 400);

        var source = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.SourceUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị nguồn.", 404);
        var target = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.TargetUnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị đích.", 404);

        var assetsToMove = await db.Assets
            .Where(a => a.ManagingUnitId == source.Id
                && a.Status != AssetStatus.LIQUIDATED
                && a.Status != AssetStatus.DESTROYED
                && a.Status != AssetStatus.WRITTEN_OFF)
            .ToListAsync(ct);

        await db.ExecuteInTransactionAsync(async token =>
        {
            foreach (var a in assetsToMove)
            {
                a.ManagingUnitId = target.Id;
                a.OperatorUserId = null;
                a.UpdatedAt = DateTimeOffset.UtcNow;
            }

            if (req.DeactivateSourceUnit)
            {
                source.IsActive = false;
                source.UpdatedAt = DateTimeOffset.UtcNow;
            }

            audit.StageLog("OrganizationUnit", source.Id, "ORG_RESTRUCTURE_BULK_HANDOVER", actorId,
                before: new { SourceUnit = source.Code, AssetCount = assetsToMove.Count },
                after: new { TargetUnit = target.Code, TransferredCount = assetsToMove.Count, req.DeactivateSourceUnit, req.Reason },
                documentRefNo: req.DecisionRefNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return new RestructureUnitResult(assetsToMove.Count, source.Name, target.Name, req.DecisionRefNo);
    }

    /// <summary>
    /// WF-01 (Điều 11.1.c, 15.1.a, 17.3): Kế hoạch mua sắm / bảo trì hằng năm.
    /// </summary>
    public async Task<List<ProcurementPlanDto>> ListProcurementPlansAsync(Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var query = db.ProcurementPlans
            .Include(p => p.Unit)
            .Include(p => p.CreatedBy)
            .AsQueryable();

        if (restrictUnitId.HasValue)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            query = query.Where(p => subtree.Contains(p.UnitId));
        }

        var list = await query.OrderByDescending(p => p.CreatedAt).ToListAsync(ct);
        return list.Select(MapPlan).ToList();
    }

    public async Task<ProcurementPlanDto> CreateProcurementPlanAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, CreateProcurementPlanRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Title))
            throw new DomainException("PLAN_TITLE_REQUIRED", "Tiêu đề kế hoạch là bắt buộc.", 400);
        if (req.LineItems is null || req.LineItems.Count == 0)
            throw new DomainException("EMPTY_PLAN_ITEMS", "Kế hoạch phải có ít nhất 1 hạng mục đề xuất.", 400);
        if (!isGlobalAdmin && req.UnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Trưởng đơn vị chỉ được lập kế hoạch mua sắm cho đơn vị mình.", 403);

        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị.", 404);

        foreach (var item in req.LineItems)
        {
            if (item.Quantity <= 0 || item.EstimatedUnitPrice < 0)
                throw new DomainException("INVALID_PLAN_ITEM", "Số lượng hạng mục phải > 0 và đơn giá dự kiến không được âm.", 400);
        }

        var catIds = req.LineItems.Select(i => i.CategoryId).Distinct().ToList();
        var existingCatIds = await db.AssetCategories.Where(c => catIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
        if (existingCatIds.Count != catIds.Count)
            throw new DomainException("CATEGORY_NOT_FOUND", "Một hoặc nhiều danh mục tài sản trong kế hoạch không tồn tại.", 404);

        var totalCost = req.LineItems.Sum(i => i.Quantity * i.EstimatedUnitPrice);
        var exceedsQuota = false;

        foreach (var item in req.LineItems)
        {
            var quota = await db.QuotaStandards
                .Where(q => q.AssetCategoryId == item.CategoryId && q.ApprovalStatus == WorkflowStatus.APPROVED)
                .OrderBy(q => q.Code)
                .FirstOrDefaultAsync(ct);
            if (quota is not null)
            {
                var existingCount = await db.Assets.CountAsync(a =>
                    a.ManagingUnitId == unit.Id && a.Model.CategoryId == item.CategoryId && a.Status == AssetStatus.IN_USE, ct);
                if (existingCount + item.Quantity > quota.MaxQuantityPerUnit || item.EstimatedUnitPrice > quota.MaxUnitPrice)
                    exceedsQuota = true;
            }
        }

        var plan = new ProcurementPlan
        {
            PlanCode = $"KH-{req.FiscalYear}-{unit.Code}-{Random.Shared.Next(100, 999)}",
            FiscalYear = req.FiscalYear,
            UnitId = unit.Id,
            BudgetSource = req.BudgetSource,
            Title = req.Title.Trim(),
            TotalEstimatedCost = totalCost,
            ExceedsQuotaWarning = exceedsQuota,
            QuotaJustification = req.QuotaJustification?.Trim(),
            Status = WorkflowStatus.PENDING_REVIEW,
            LineItemsJson = JsonDocument.Parse(JsonSerializer.Serialize(req.LineItems)),
            CreatedById = actorId
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(plan);
            audit.StageLog("ProcurementPlan", plan.Id, "CREATE_PROCUREMENT_PLAN", actorId,
                after: new { plan.PlanCode, plan.FiscalYear, Unit = unit.Code, plan.TotalEstimatedCost, plan.ExceedsQuotaWarning },
                documentRefNo: plan.PlanCode);
            await db.SaveChangesAsync(token);
        }, ct);

        var saved = await db.ProcurementPlans.Include(p => p.Unit).Include(p => p.CreatedBy).FirstAsync(p => p.Id == plan.Id, ct);
        return MapPlan(saved);
    }

    public async Task<ProcurementPlanDto> AdvanceProcurementPlanAsync(
        Guid actorId, SystemRole[] actorRoles, Guid planId, string decision, CancellationToken ct = default)
    {
        var action = (decision ?? string.Empty).Trim().ToUpperInvariant();
        if (action is not ("APPROVE" or "REJECT"))
            throw new DomainException("INVALID_PLAN_DECISION", "Quyết định xử lý kế hoạch chỉ được phép là APPROVE hoặc REJECT.", 400);

        var isHtAdmin = actorRoles.Contains(SystemRole.INFRA_IT_ADMIN);
        var isFinance = actorRoles.Contains(SystemRole.FINANCE_STAFF);
        var isRector = actorRoles.Contains(SystemRole.RECTOR);
        Guid? delegatorId = null;
        if (!isRector)
            delegatorId = await delegationService.ResolveDelegatorForApprovalAsync(actorId, "PROCUREMENT", ct);

        if (!isHtAdmin && !isFinance && !isRector && !delegatorId.HasValue)
            throw new DomainException("BR_16_APPROVAL_FORBIDDEN",
                "Chỉ Phòng HT&CNTT, Phòng Tài chính, Hiệu trưởng hoặc PHT được ủy quyền (PROCUREMENT) mới được xử lý kế hoạch.", 403);

        var plan = await db.ProcurementPlans.Include(p => p.Unit).Include(p => p.CreatedBy)
            .FirstOrDefaultAsync(p => p.Id == planId, ct)
            ?? throw new DomainException("PLAN_NOT_FOUND", "Không tìm thấy kế hoạch mua sắm.", 404);

        await db.ExecuteInTransactionAsync(async token =>
        {
            if (action == "REJECT")
            {
                if (plan.Status is WorkflowStatus.APPROVED or WorkflowStatus.COMPLETED or WorkflowStatus.REJECTED or WorkflowStatus.CANCELLED)
                    throw new DomainException("INVALID_PLAN_TRANSITION", "Không thể từ chối kế hoạch đã phê duyệt, hoàn tất hoặc đã kết thúc.", 422);

                plan.Status = WorkflowStatus.REJECTED;
                if (!isHtAdmin && !isFinance && !isRector && delegatorId.HasValue)
                    plan.ActedAsDelegateForId = delegatorId;
            }
            else if (plan.Status == WorkflowStatus.PENDING_REVIEW && isHtAdmin)
            {
                // Phòng HT&CNTT rà soát, thẩm định -> chuyển Phòng Tài chính lập dự toán
                plan.ReviewedByHtId = actorId;
                plan.Status = WorkflowStatus.PENDING_APPROVAL;
            }
            else if (plan.Status == WorkflowStatus.PENDING_APPROVAL && isFinance && plan.BudgetedByFinanceId is null)
            {
                plan.BudgetedByFinanceId = actorId;
            }
            else if (plan.Status == WorkflowStatus.PENDING_APPROVAL && (isRector || delegatorId.HasValue))
            {
                if (plan.BudgetedByFinanceId is null)
                    throw new DomainException("WF01_FINANCE_STEP_REQUIRED", "Kế hoạch mua sắm phải qua bước lập dự toán của Phòng Tài chính trước khi phê duyệt.", 422);
                plan.ApprovedByRectorId = actorId;
                plan.ActedAsDelegateForId = isRector ? null : delegatorId;
                plan.Status = WorkflowStatus.APPROVED;
            }
            else
            {
                throw new DomainException("INVALID_PLAN_TRANSITION", "Vai trò hiện tại hoặc trạng thái kế hoạch không hợp lệ để chuyển bước.", 422);
            }

            plan.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("ProcurementPlan", plan.Id, $"PLAN_{action}", actorId,
                after: new { plan.PlanCode, plan.Status, plan.ReviewedByHtId, plan.BudgetedByFinanceId, plan.ApprovedByRectorId, plan.ActedAsDelegateForId },
                actedAsDelegateForId: plan.ActedAsDelegateForId,
                documentRefNo: plan.PlanCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return MapPlan(plan);
    }

    public async Task<ProcurementPlanDto> GetProcurementPlanDetailAsync(Guid id, Guid? restrictUnitId = null, CancellationToken ct = default)
    {
        var plan = await db.ProcurementPlans.Include(p => p.Unit).Include(p => p.CreatedBy)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new DomainException("PLAN_NOT_FOUND", "Không tìm thấy kế hoạch mua sắm.", 404);
        if (restrictUnitId.HasValue)
        {
            var subtree = await catalogService.GetUnitSubtreeIdsAsync(restrictUnitId.Value, ct);
            if (!subtree.Contains(plan.UnitId))
                throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xem kế hoạch mua sắm của đơn vị khác.", 403);
        }
        return MapPlan(plan);
    }

    public async Task<ProcurementPlanDto> UpdateProcurementPlanAsync(
        Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid id, UpdateProcurementPlanRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Title))
            throw new DomainException("PLAN_TITLE_REQUIRED", "Tiêu đề kế hoạch là bắt buộc.", 400);
        if (req.LineItems is null || req.LineItems.Count == 0)
            throw new DomainException("EMPTY_PLAN_ITEMS", "Kế hoạch phải có ít nhất 1 hạng mục đề xuất.", 400);

        var plan = await db.ProcurementPlans.Include(p => p.Unit).Include(p => p.CreatedBy)
            .FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new DomainException("PLAN_NOT_FOUND", "Không tìm thấy kế hoạch mua sắm.", 404);
        if (!isGlobalAdmin && plan.UnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền sửa kế hoạch mua sắm của đơn vị khác.", 403);
        if (plan.Status is not (WorkflowStatus.DRAFT or WorkflowStatus.PENDING_REVIEW))
            throw new DomainException("PLAN_LOCKED", "Chỉ được sửa kế hoạch khi còn ở trạng thái Nháp hoặc Chờ thẩm định.", 422);

        foreach (var item in req.LineItems)
        {
            if (item.Quantity <= 0 || item.EstimatedUnitPrice < 0)
                throw new DomainException("INVALID_PLAN_ITEM", "Số lượng hạng mục phải > 0 và đơn giá dự kiến không được âm.", 400);
        }

        var catIds = req.LineItems.Select(i => i.CategoryId).Distinct().ToList();
        var existingCatIds = await db.AssetCategories.Where(c => catIds.Contains(c.Id)).Select(c => c.Id).ToListAsync(ct);
        if (existingCatIds.Count != catIds.Count)
            throw new DomainException("CATEGORY_NOT_FOUND", "Một hoặc nhiều danh mục tài sản trong kế hoạch không tồn tại.", 404);

        var totalCost = req.LineItems.Sum(i => i.Quantity * i.EstimatedUnitPrice);
        var exceedsQuota = false;
        foreach (var item in req.LineItems)
        {
            var quota = await db.QuotaStandards
                .Where(q => q.AssetCategoryId == item.CategoryId && q.ApprovalStatus == WorkflowStatus.APPROVED)
                .OrderBy(q => q.Code)
                .FirstOrDefaultAsync(ct);
            if (quota is not null)
            {
                var existingCount = await db.Assets.CountAsync(a =>
                    a.ManagingUnitId == plan.UnitId && a.Model.CategoryId == item.CategoryId && a.Status == AssetStatus.IN_USE, ct);
                if (existingCount + item.Quantity > quota.MaxQuantityPerUnit || item.EstimatedUnitPrice > quota.MaxUnitPrice)
                    exceedsQuota = true;
            }
        }

        var before = new { plan.Title, plan.FiscalYear, plan.BudgetSource, plan.TotalEstimatedCost };
        await db.ExecuteInTransactionAsync(async token =>
        {
            plan.FiscalYear = req.FiscalYear;
            plan.BudgetSource = req.BudgetSource;
            plan.Title = req.Title.Trim();
            plan.TotalEstimatedCost = totalCost;
            plan.ExceedsQuotaWarning = exceedsQuota;
            plan.QuotaJustification = req.QuotaJustification?.Trim();
            plan.LineItemsJson = JsonDocument.Parse(JsonSerializer.Serialize(req.LineItems));
            plan.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("ProcurementPlan", plan.Id, "UPDATE_PROCUREMENT_PLAN", actorId,
                before: before, after: new { plan.Title, plan.FiscalYear, plan.TotalEstimatedCost }, documentRefNo: plan.PlanCode);
            await db.SaveChangesAsync(token);
        }, ct);

        return MapPlan(plan);
    }

    public async Task DeleteProcurementPlanAsync(Guid actorId, Guid actorUnitId, bool isGlobalAdmin, Guid id, CancellationToken ct = default)
    {
        var plan = await db.ProcurementPlans.FirstOrDefaultAsync(p => p.Id == id, ct)
            ?? throw new DomainException("PLAN_NOT_FOUND", "Không tìm thấy kế hoạch mua sắm.", 404);
        if (!isGlobalAdmin && plan.UnitId != actorUnitId)
            throw new DomainException("UNIT_SCOPE_FORBIDDEN", "Bạn không có quyền xóa kế hoạch mua sắm của đơn vị khác.", 403);
        if (plan.Status is WorkflowStatus.APPROVED or WorkflowStatus.COMPLETED)
            throw new DomainException("PLAN_DELETE_FORBIDDEN", "Không thể xóa kế hoạch mua sắm đã được phê duyệt.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("ProcurementPlan", plan.Id, "DELETE_PROCUREMENT_PLAN", actorId,
                before: new { plan.PlanCode, plan.Title, plan.Status }, documentRefNo: plan.PlanCode);
            db.Remove(plan);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    private async Task ValidateTargetLocationAndUserAsync(Guid? locationId, Guid? userId, CancellationToken ct)
    {
        if (locationId.HasValue)
        {
            var loc = await db.Locations.FirstOrDefaultAsync(l => l.Id == locationId.Value, ct)
                ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy phòng/vị trí đích.", 404);
            if (!loc.IsActive)
                throw new DomainException("LOCATION_INACTIVE", "Phòng/vị trí đích đang ngừng hoạt động.", 422);
        }

        if (userId.HasValue)
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId.Value, ct)
                ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ nhận tài sản.", 404);
            if (!user.IsActive)
                throw new DomainException("USER_INACTIVE", "Cán bộ nhận tài sản đang bị khóa tài khoản.", 422);
        }
    }

    private async Task<TransferRequestDto> GetTransferDtoAsync(Guid id, CancellationToken ct)
    {
        var t = await db.TransferRequests
            .Include(x => x.Asset).Include(x => x.FromUnit).Include(x => x.ToUnit)
            .Include(x => x.FromLocation).Include(x => x.ToLocation).Include(x => x.RequestedBy)
            .Include(x => x.Items).ThenInclude(i => i.Asset)
            .Include(x => x.Items).ThenInclude(i => i.FromLocation)
            .Include(x => x.Items).ThenInclude(i => i.ToLocation)
            .Include(x => x.Items).ThenInclude(i => i.ToAssignedUser)
            .FirstAsync(x => x.Id == id, ct);
        return MapTransfer(t);
    }

    private async Task<DisposalRequestDto> GetDisposalDtoAsync(Guid id, CancellationToken ct)
    {
        var d = await db.DisposalRequests.Include(x => x.Asset).Include(x => x.RequestedBy)
            .FirstAsync(x => x.Id == id, ct);
        return MapDisposal(d);
    }

    private static TransferRequestDto MapTransfer(TransferRequest t)
    {
        var items = t.Items
            .OrderBy(i => i.Asset.AssetCode)
            .Select(i => new TransferMinuteItemDto(
                i.Id, i.AssetId, i.Asset.AssetCode, i.Asset.Name,
                i.FromLocation?.Name, i.ToLocation?.Name, i.ToAssignedUser?.FullName))
            .ToList();

        return new TransferRequestDto(
            t.Id, t.RequestNo, t.AssetId, t.Asset.AssetCode, t.Asset.Name, t.Scope,
            t.FromUnitId, t.FromUnit.Name, t.ToUnitId, t.ToUnit.Name,
            t.FromLocationId, t.FromLocation?.Name, t.ToLocationId, t.ToLocation?.Name,
            t.Reason, t.PaymentAmount, t.Status, t.RequestedBy.FullName,
            t.ApprovedById, t.ActedAsDelegateForId, t.ConfirmedByHtId, t.CreatedAt, t.CompletedAt,
            t.MinuteDate ?? DateOnly.FromDateTime(t.CreatedAt.DateTime),
            t.IsUserAssignment, t.IsLocked, t.SignedMinuteFileName,
            items.Count > 0 ? items.Count : 1,
            items,
            t.ToAssignedUserId);
    }

    private static DisposalRequestDto MapDisposal(DisposalRequest d) =>
        new(d.Id, d.RequestNo, d.AssetId, d.Asset.AssetCode, d.Asset.Name, d.Asset.OriginalCost,
            d.Method, d.DestroyTechnique, d.Reason, d.RequiresMoetApproval,
            d.ProceedsAmount, d.ExpenseAmount, d.NetSupplementAmount, d.DecisionRefNo,
            d.Status, d.RequestedBy.FullName, d.SalvagedAssetId, d.CreatedAt, d.CompletedAt);

    private static ProcurementPlanDto MapPlan(ProcurementPlan p) =>
        new(p.Id, p.PlanCode, p.FiscalYear, p.UnitId, p.Unit.Name, p.BudgetSource,
            p.Title, p.TotalEstimatedCost, p.ExceedsQuotaWarning, p.QuotaJustification,
            p.Status, p.LineItemsJson.RootElement.GetRawText(), p.CreatedBy.FullName, p.CreatedAt);
}
