using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

public class AssetCatalogService(
    IAppDbContext db,
    IAuditLogService audit,
    IExcelAssetImportService excelImport)
{
    private const decimal MaxMonetaryAmount = 10_000_000_000_000_000m;
    public async Task<List<AssetCategoryDto>> ListCategoriesAsync(CancellationToken ct = default)
    {
        var list = await db.AssetCategories.OrderBy(c => c.Code).ToListAsync(ct);
        return list.Select(c => new AssetCategoryDto(
            c.Id, c.Code, c.Name, c.AssetClass, c.IsBuildingOrFacility,
            c.DefaultDepreciationRate, c.DefaultUsefulLifeMonths, c.SpecSchemaJson.RootElement.GetRawText())).ToList();
    }

    public async Task<AssetCategoryDto> CreateCategoryAsync(Guid actorId, CreateCategoryRequest req, CancellationToken ct = default)
    {
        var code = req.Code.Trim().ToUpperInvariant();
        if (req.DefaultDepreciationRate is < 0 or > 100)
            throw new DomainException("INVALID_DEPRECIATION_RATE", "Tỷ lệ hao mòn/khấu hao mặc định phải từ 0% đến 100%.", 400);

        bool duplicateCat;
        if (IsAscii(code))
        {
            var codeLower = code.ToLowerInvariant();
            duplicateCat = await db.AssetCategories.AnyAsync(c => c.Code.ToLower() == codeLower, ct);
        }
        else
        {
            var existingCatCodes = await db.AssetCategories
                .Where(c => c.Code.Length == code.Length)
                .Select(c => c.Code)
                .ToListAsync(ct);
            duplicateCat = existingCatCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        }

        if (duplicateCat)
            throw new DomainException("CATEGORY_DUPLICATE", $"Mã danh mục '{code}' đã tồn tại.", 409);

        var entity = new AssetCategory
        {
            Code = code,
            Name = req.Name.Trim(),
            AssetClass = req.AssetClass,
            IsBuildingOrFacility = req.IsBuildingOrFacility,
            DefaultDepreciationRate = req.DefaultDepreciationRate,
            DefaultUsefulLifeMonths = req.DefaultUsefulLifeMonths,
            SpecSchemaJson = ParseJsonOrDefault(req.SpecSchemaJson)
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("AssetCategory", entity.Id, "CREATE_CATEGORY", actorId, after: new { entity.Code, entity.Name, entity.AssetClass });
            await db.SaveChangesAsync(token);
        }, ct);

        return new AssetCategoryDto(entity.Id, entity.Code, entity.Name, entity.AssetClass,
            entity.IsBuildingOrFacility, entity.DefaultDepreciationRate, entity.DefaultUsefulLifeMonths,
            entity.SpecSchemaJson.RootElement.GetRawText());
    }

    public async Task<AssetCategoryDto> GetCategoryAsync(Guid id, CancellationToken ct = default)
    {
        var c = await db.AssetCategories.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);
        return new AssetCategoryDto(c.Id, c.Code, c.Name, c.AssetClass, c.IsBuildingOrFacility,
            c.DefaultDepreciationRate, c.DefaultUsefulLifeMonths, c.SpecSchemaJson.RootElement.GetRawText());
    }

    public async Task<AssetCategoryDto> UpdateCategoryAsync(Guid actorId, Guid id, UpdateCategoryRequest req, CancellationToken ct = default)
    {
        var entity = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new DomainException("CATEGORY_INVALID_INPUT", "Tên danh mục là bắt buộc.", 400);
        if (req.DefaultDepreciationRate is < 0 or > 100)
            throw new DomainException("INVALID_DEPRECIATION_RATE", "Tỷ lệ hao mòn/khấu hao mặc định phải từ 0% đến 100%.", 400);

        var before = new { entity.Name, entity.AssetClass, entity.IsBuildingOrFacility, entity.DefaultDepreciationRate, entity.DefaultUsefulLifeMonths };
        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.Name = req.Name.Trim();
            entity.AssetClass = req.AssetClass;
            entity.IsBuildingOrFacility = req.IsBuildingOrFacility;
            entity.DefaultDepreciationRate = req.DefaultDepreciationRate;
            entity.DefaultUsefulLifeMonths = req.DefaultUsefulLifeMonths;
            if (req.SpecSchemaJson is not null)
                entity.SpecSchemaJson = ParseJsonOrDefault(req.SpecSchemaJson);
            entity.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("AssetCategory", entity.Id, "UPDATE_CATEGORY", actorId,
                before: before,
                after: new { entity.Name, entity.AssetClass, entity.DefaultDepreciationRate, entity.DefaultUsefulLifeMonths });
            await db.SaveChangesAsync(token);
        }, ct);

        return new AssetCategoryDto(entity.Id, entity.Code, entity.Name, entity.AssetClass,
            entity.IsBuildingOrFacility, entity.DefaultDepreciationRate, entity.DefaultUsefulLifeMonths,
            entity.SpecSchemaJson.RootElement.GetRawText());
    }

    public async Task DeleteCategoryAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var entity = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == id, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);

        if (await db.AssetModels.AnyAsync(m => m.CategoryId == id, ct))
            throw new DomainException("CATEGORY_IN_USE", "Không thể xóa danh mục đang có dòng thiết bị (Model) sử dụng.", 422);
        if (await db.QuotaStandards.AnyAsync(q => q.AssetCategoryId == id, ct))
            throw new DomainException("CATEGORY_IN_USE", "Không thể xóa danh mục đang gắn tiêu chuẩn định mức.", 422);
        if (await db.ConsumableBatches.AnyAsync(c => c.CategoryId == id, ct))
            throw new DomainException("CATEGORY_IN_USE", "Không thể xóa danh mục đang có lô vật tư tiêu hao.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("AssetCategory", entity.Id, "DELETE_CATEGORY", actorId, before: new { entity.Code, entity.Name });
            db.Remove(entity);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<QuotaStandardDto>> ListQuotasAsync(CancellationToken ct = default)
    {
        var list = await db.QuotaStandards.Include(q => q.AssetCategory).OrderBy(q => q.Code).ToListAsync(ct);
        return list.Select(q => new QuotaStandardDto(
            q.Id, q.Code, q.Name, q.QuotaCategory, q.AssetCategoryId, q.AssetCategory.Name,
            q.MaxQuantityPerUnit, q.MaxUnitPrice, q.ApprovalStatus)).ToList();
    }

    public async Task<QuotaStandardDto> CreateQuotaAsync(Guid actorId, CreateQuotaRequest req, CancellationToken ct = default)
    {
        var code = req.Code.Trim().ToUpperInvariant();
        bool duplicateQuota;
        if (IsAscii(code))
        {
            var codeLower = code.ToLowerInvariant();
            duplicateQuota = await db.QuotaStandards.AnyAsync(q => q.Code.ToLower() == codeLower, ct);
        }
        else
        {
            var existingQuotaCodes = await db.QuotaStandards
                .Where(q => q.Code.Length == code.Length)
                .Select(q => q.Code)
                .ToListAsync(ct);
            duplicateQuota = existingQuotaCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        }

        if (duplicateQuota)
            throw new DomainException("QUOTA_DUPLICATE", $"Mã định mức '{code}' đã tồn tại.", 409);

        var cat = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == req.AssetCategoryId, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);

        var entity = new QuotaStandard
        {
            Code = code,
            Name = req.Name.Trim(),
            QuotaCategory = req.QuotaCategory,
            AssetCategoryId = cat.Id,
            MaxQuantityPerUnit = req.MaxQuantityPerUnit,
            MaxUnitPrice = req.MaxUnitPrice,
            ApprovalStatus = WorkflowStatus.APPROVED
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("QuotaStandard", entity.Id, "CREATE_QUOTA", actorId, after: new { entity.Code, entity.Name, entity.MaxQuantityPerUnit, entity.MaxUnitPrice });
            await db.SaveChangesAsync(token);
        }, ct);

        return new QuotaStandardDto(entity.Id, entity.Code, entity.Name, entity.QuotaCategory,
            cat.Id, cat.Name, entity.MaxQuantityPerUnit, entity.MaxUnitPrice, entity.ApprovalStatus);
    }

    public async Task<QuotaStandardDto> GetQuotaAsync(Guid id, CancellationToken ct = default)
    {
        var q = await db.QuotaStandards.Include(x => x.AssetCategory).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("QUOTA_NOT_FOUND", "Không tìm thấy tiêu chuẩn định mức.", 404);
        return new QuotaStandardDto(q.Id, q.Code, q.Name, q.QuotaCategory, q.AssetCategoryId,
            q.AssetCategory.Name, q.MaxQuantityPerUnit, q.MaxUnitPrice, q.ApprovalStatus);
    }

    public async Task<QuotaStandardDto> UpdateQuotaAsync(Guid actorId, Guid id, UpdateQuotaRequest req, CancellationToken ct = default)
    {
        var entity = await db.QuotaStandards.FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new DomainException("QUOTA_NOT_FOUND", "Không tìm thấy tiêu chuẩn định mức.", 404);
        var cat = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == req.AssetCategoryId, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);

        var before = new { entity.Name, entity.QuotaCategory, entity.MaxQuantityPerUnit, entity.MaxUnitPrice };
        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.Name = req.Name.Trim();
            entity.QuotaCategory = req.QuotaCategory;
            entity.AssetCategoryId = cat.Id;
            entity.MaxQuantityPerUnit = Math.Max(1, req.MaxQuantityPerUnit);
            entity.MaxUnitPrice = Math.Max(0, req.MaxUnitPrice);
            entity.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("QuotaStandard", entity.Id, "UPDATE_QUOTA", actorId,
                before: before,
                after: new { entity.Name, entity.QuotaCategory, entity.MaxQuantityPerUnit, entity.MaxUnitPrice });
            await db.SaveChangesAsync(token);
        }, ct);

        return new QuotaStandardDto(entity.Id, entity.Code, entity.Name, entity.QuotaCategory,
            cat.Id, cat.Name, entity.MaxQuantityPerUnit, entity.MaxUnitPrice, entity.ApprovalStatus);
    }

    public async Task DeleteQuotaAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var entity = await db.QuotaStandards.FirstOrDefaultAsync(q => q.Id == id, ct)
            ?? throw new DomainException("QUOTA_NOT_FOUND", "Không tìm thấy tiêu chuẩn định mức.", 404);

        if (await db.Assets.AnyAsync(a => a.QuotaStandardId == id, ct))
            throw new DomainException("QUOTA_IN_USE", "Không thể xóa định mức đang gắn với tài sản đã cấp phát.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("QuotaStandard", entity.Id, "DELETE_QUOTA", actorId, before: new { entity.Code, entity.Name });
            db.Remove(entity);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<AssetModelDto>> ListModelsAsync(CancellationToken ct = default)
    {
        var list = await db.AssetModels.Include(m => m.Category).OrderBy(m => m.Code).ToListAsync(ct);
        return list.Select(m => new AssetModelDto(
            m.Id, m.Code, m.Name, m.CategoryId, m.Category.Name, m.Category.AssetClass,
            m.Category.IsBuildingOrFacility, m.Manufacturer, m.MaintenanceIntervalDays,
            m.DefaultSpecsJson.RootElement.GetRawText())).ToList();
    }

    public async Task<AssetModelDto> CreateModelAsync(Guid actorId, CreateModelRequest req, CancellationToken ct = default)
    {
        var code = req.Code.Trim().ToUpperInvariant();
        bool duplicateModel;
        if (IsAscii(code))
        {
            var codeLower = code.ToLowerInvariant();
            duplicateModel = await db.AssetModels.AnyAsync(m => m.Code.ToLower() == codeLower, ct);
        }
        else
        {
            var existingModelCodes = await db.AssetModels
                .Where(m => m.Code.Length == code.Length)
                .Select(m => m.Code)
                .ToListAsync(ct);
            duplicateModel = existingModelCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        }

        if (duplicateModel)
            throw new DomainException("MODEL_DUPLICATE", $"Mã dòng thiết bị '{code}' đã tồn tại.", 409);

        var cat = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == req.CategoryId, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);

        var entity = new AssetModel
        {
            Code = code,
            Name = req.Name.Trim(),
            CategoryId = cat.Id,
            Manufacturer = req.Manufacturer.Trim(),
            MaintenanceIntervalDays = req.MaintenanceIntervalDays,
            DefaultSpecsJson = ParseJsonOrDefault(req.DefaultSpecsJson)
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("AssetModel", entity.Id, "CREATE_MODEL", actorId, after: new { entity.Code, entity.Name, entity.Manufacturer });
            await db.SaveChangesAsync(token);
        }, ct);

        return new AssetModelDto(entity.Id, entity.Code, entity.Name, cat.Id, cat.Name, cat.AssetClass,
            cat.IsBuildingOrFacility, entity.Manufacturer, entity.MaintenanceIntervalDays,
            entity.DefaultSpecsJson.RootElement.GetRawText());
    }

    public async Task<AssetModelDto> GetModelAsync(Guid id, CancellationToken ct = default)
    {
        var m = await db.AssetModels.Include(x => x.Category).FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new DomainException("MODEL_NOT_FOUND", "Không tìm thấy dòng thiết bị.", 404);
        return new AssetModelDto(m.Id, m.Code, m.Name, m.CategoryId, m.Category.Name, m.Category.AssetClass,
            m.Category.IsBuildingOrFacility, m.Manufacturer, m.MaintenanceIntervalDays,
            m.DefaultSpecsJson.RootElement.GetRawText());
    }

    public async Task<AssetModelDto> UpdateModelAsync(Guid actorId, Guid id, UpdateModelRequest req, CancellationToken ct = default)
    {
        var entity = await db.AssetModels.FirstOrDefaultAsync(m => m.Id == id, ct)
            ?? throw new DomainException("MODEL_NOT_FOUND", "Không tìm thấy dòng thiết bị.", 404);
        var cat = await db.AssetCategories.FirstOrDefaultAsync(c => c.Id == req.CategoryId, ct)
            ?? throw new DomainException("CATEGORY_NOT_FOUND", "Không tìm thấy danh mục tài sản.", 404);

        var before = new { entity.Name, entity.Manufacturer, entity.MaintenanceIntervalDays };
        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.Name = req.Name.Trim();
            entity.CategoryId = cat.Id;
            entity.Manufacturer = req.Manufacturer.Trim();
            entity.MaintenanceIntervalDays = req.MaintenanceIntervalDays;
            if (req.DefaultSpecsJson is not null)
                entity.DefaultSpecsJson = ParseJsonOrDefault(req.DefaultSpecsJson);
            entity.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("AssetModel", entity.Id, "UPDATE_MODEL", actorId,
                before: before,
                after: new { entity.Name, entity.Manufacturer, entity.MaintenanceIntervalDays });
            await db.SaveChangesAsync(token);
        }, ct);

        return new AssetModelDto(entity.Id, entity.Code, entity.Name, cat.Id, cat.Name, cat.AssetClass,
            cat.IsBuildingOrFacility, entity.Manufacturer, entity.MaintenanceIntervalDays,
            entity.DefaultSpecsJson.RootElement.GetRawText());
    }

    public async Task DeleteModelAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var entity = await db.AssetModels.FirstOrDefaultAsync(m => m.Id == id, ct)
            ?? throw new DomainException("MODEL_NOT_FOUND", "Không tìm thấy dòng thiết bị.", 404);

        if (await db.Assets.AnyAsync(a => a.ModelId == id, ct))
            throw new DomainException("MODEL_IN_USE", "Không thể xóa dòng thiết bị đang có tài sản sử dụng.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("AssetModel", entity.Id, "DELETE_MODEL", actorId, before: new { entity.Code, entity.Name });
            db.Remove(entity);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<List<AssetDto>> ListAssetsAsync(
        string? search, Guid? unitId, AssetStatus? status, AssetClass? assetClass, FundingSource? fundingSource,
        Guid? restrictToUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var query = QueryAssetsWithIncludes();

        if (!canSeeStateSecret)
            query = query.Where(a => !a.IsStateSecret);

        if (restrictToUnitId.HasValue)
        {
            var allowedUnitIds = await GetUnitSubtreeIdsAsync(restrictToUnitId.Value, ct);
            query = query.Where(a => allowedUnitIds.Contains(a.ManagingUnitId));
        }

        string? unicodeSearch = null;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var termRaw = search.Trim();
            if (IsAscii(termRaw))
            {
                var term = termRaw.ToLowerInvariant();
                query = query.Where(a =>
                    a.AssetCode.ToLower().Contains(term) ||
                    a.QrCode.ToLower().Contains(term) ||
                    a.Name.ToLower().Contains(term));
            }
            else
            {
                unicodeSearch = termRaw;
            }
        }

        if (unitId.HasValue)
        {
            var filterUnits = await GetUnitSubtreeIdsAsync(unitId.Value, ct);
            query = query.Where(a => filterUnits.Contains(a.ManagingUnitId));
        }
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);
        if (assetClass.HasValue) query = query.Where(a => a.AssetClass == assetClass.Value);
        if (fundingSource.HasValue) query = query.Where(a => a.FundingSource == fundingSource.Value);

        var items = await query.OrderByDescending(a => a.CreatedAt).ToListAsync(ct);
        if (unicodeSearch is not null)
        {
            items = items.Where(a =>
                a.AssetCode.Contains(unicodeSearch, StringComparison.OrdinalIgnoreCase) ||
                a.QrCode.Contains(unicodeSearch, StringComparison.OrdinalIgnoreCase) ||
                a.Name.Contains(unicodeSearch, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return items.Select(MapAsset).ToList();
    }

    public async Task<IQueryable<Asset>> BuildFilteredAssetQueryAsync(
        AssetQueryFilter filter, Guid? restrictToUnitId, bool canSeeStateSecret = true, Guid? actorUserId = null, CancellationToken ct = default)
    {
        var query = QueryAssetsWithIncludes();

        if (!canSeeStateSecret)
            query = query.Where(a => !a.IsStateSecret);

        if (restrictToUnitId.HasValue)
        {
            var allowedUnits = await GetUnitSubtreeIdsAsync(restrictToUnitId.Value, ct);
            query = query.Where(a => allowedUnits.Contains(a.ManagingUnitId));
        }

        if (filter.OnlyMyCustody && actorUserId.HasValue)
        {
            var uid = actorUserId.Value;
            query = query.Where(a =>
                a.OperatorUserId == uid ||
                (a.CurrentLocation != null && a.CurrentLocation.CustodianUserId == uid));
        }

        if (filter.UnitId.HasValue)
        {
            var filterUnits = await GetUnitSubtreeIdsAsync(filter.UnitId.Value, ct);
            query = query.Where(a => filterUnits.Contains(a.ManagingUnitId));
        }

        if (!string.IsNullOrWhiteSpace(filter.Search) && IsAscii(filter.Search.Trim()))
        {
            var s = filter.Search.Trim().ToLowerInvariant();
            query = query.Where(a =>
                a.AssetCode.ToLower().Contains(s) ||
                (a.BatchCode != null && a.BatchCode.ToLower().Contains(s)) ||
                a.QrCode.ToLower().Contains(s) ||
                a.Name.ToLower().Contains(s) ||
                (a.ReceiptVoucherNo != null && a.ReceiptVoucherNo.ToLower().Contains(s)));
        }

        if (!string.IsNullOrWhiteSpace(filter.BatchCode) && IsAscii(filter.BatchCode.Trim()))
        {
            var bc = filter.BatchCode.Trim().ToLowerInvariant();
            query = query.Where(a => (a.BatchCode != null && a.BatchCode.ToLower() == bc) || a.AssetCode.ToLower() == bc);
        }

        if (!string.IsNullOrWhiteSpace(filter.ReceiptVoucherNo) && IsAscii(filter.ReceiptVoucherNo.Trim()))
        {
            var rv = filter.ReceiptVoucherNo.Trim().ToLowerInvariant();
            query = query.Where(a => a.ReceiptVoucherNo != null && a.ReceiptVoucherNo.ToLower() == rv);
        }

        if (filter.PurchaseYear.HasValue)
            query = query.Where(a => a.PurchaseYear == filter.PurchaseYear.Value || (a.PurchaseYear == null && a.PutInUseDate.HasValue && a.PutInUseDate.Value.Year == filter.PurchaseYear.Value));

        if (filter.LocationId.HasValue)
            query = query.Where(a => a.CurrentLocationId == filter.LocationId.Value || a.HomeLocationId == filter.LocationId.Value);

        if (filter.CategoryId.HasValue)
            query = query.Where(a => a.Model.CategoryId == filter.CategoryId.Value);

        if (filter.Status.HasValue)
            query = query.Where(a => a.Status == filter.Status.Value);

        if (filter.AssetClass.HasValue)
            query = query.Where(a => a.AssetClass == filter.AssetClass.Value);

        if (filter.FundingSource.HasValue)
            query = query.Where(a => a.FundingSource == filter.FundingSource.Value);

        return query;
    }

    public async Task<PagedAssetsResponse<AssetDto>> ListAssetsPagedAsync(
        AssetQueryFilter filter, Guid? restrictToUnitId = null, bool canSeeStateSecret = true, Guid? actorUserId = null, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 5, 200);
        var query = await BuildFilteredAssetQueryAsync(filter, restrictToUnitId, canSeeStateSecret, actorUserId, ct);

        int totalCount;
        List<Asset> rows;
        if (HasNonAsciiTextFilter(filter))
        {
            var filtered = ApplyNonAsciiTextFilters(await query.ToListAsync(ct), filter);
            var sorted = ApplyAssetSortingInMemory(filtered, filter.SortBy, filter.SortDir).ToList();
            totalCount = sorted.Count;
            rows = sorted.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        }
        else
        {
            query = ApplyAssetSorting(query, filter.SortBy, filter.SortDir);
            totalCount = await query.CountAsync(ct);
            rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        }

        var (vouchers, years) = await GetFilterFacetsAsync(restrictToUnitId, canSeeStateSecret, ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));

        return new PagedAssetsResponse<AssetDto>(rows.Select(MapAsset).ToList(), totalCount, page, pageSize, totalPages, vouchers, years);
    }

    public async Task<List<AssetDto>> ExportAssetsAsync(
        AssetQueryFilter filter, Guid? restrictToUnitId = null, bool canSeeStateSecret = true, Guid? actorUserId = null, CancellationToken ct = default)
    {
        var query = await BuildFilteredAssetQueryAsync(filter, restrictToUnitId, canSeeStateSecret, actorUserId, ct);
        List<Asset> rows;
        if (HasNonAsciiTextFilter(filter))
        {
            var filtered = ApplyNonAsciiTextFilters(await query.ToListAsync(ct), filter);
            rows = ApplyAssetSortingInMemory(filtered, filter.SortBy, filter.SortDir).ToList();
        }
        else
        {
            query = ApplyAssetSorting(query, filter.SortBy, filter.SortDir);
            rows = await query.ToListAsync(ct);
        }
        return rows.Select(MapAsset).ToList();
    }

    private static IQueryable<Asset> ApplyAssetSorting(IQueryable<Asset> query, string? sortBy, string? sortDir)
    {
        var isDesc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
        return (sortBy?.ToLowerInvariant()) switch
        {
            "code" => isDesc ? query.OrderByDescending(a => a.AssetCode) : query.OrderBy(a => a.AssetCode),
            "cost" => isDesc ? query.OrderByDescending(a => a.OriginalCost) : query.OrderBy(a => a.OriginalCost),
            "year" => isDesc ? query.OrderByDescending(a => a.PurchaseYear ?? 0).ThenByDescending(a => a.AssetCode) : query.OrderBy(a => a.PurchaseYear ?? 0).ThenBy(a => a.AssetCode),
            "created" => isDesc ? query.OrderByDescending(a => a.CreatedAt) : query.OrderBy(a => a.CreatedAt),
            _ => isDesc ? query.OrderByDescending(a => a.Name).ThenByDescending(a => a.AssetCode) : query.OrderBy(a => a.Name).ThenBy(a => a.AssetCode)
        };
    }

    private static IEnumerable<Asset> ApplyAssetSortingInMemory(IEnumerable<Asset> items, string? sortBy, string? sortDir)
    {
        var isDesc = string.Equals(sortDir, "desc", StringComparison.OrdinalIgnoreCase);
        return (sortBy?.ToLowerInvariant()) switch
        {
            "code" => isDesc ? items.OrderByDescending(a => a.AssetCode) : items.OrderBy(a => a.AssetCode),
            "cost" => isDesc ? items.OrderByDescending(a => a.OriginalCost) : items.OrderBy(a => a.OriginalCost),
            "year" => isDesc ? items.OrderByDescending(a => a.PurchaseYear ?? 0).ThenByDescending(a => a.AssetCode) : items.OrderBy(a => a.PurchaseYear ?? 0).ThenBy(a => a.AssetCode),
            "created" => isDesc ? items.OrderByDescending(a => a.CreatedAt) : items.OrderBy(a => a.CreatedAt),
            _ => isDesc ? items.OrderByDescending(a => a.Name).ThenByDescending(a => a.AssetCode) : items.OrderBy(a => a.Name).ThenBy(a => a.AssetCode)
        };
    }

    public async Task<PagedAssetsResponse<AssetBatchSummaryDto>> ListAssetBatchesPagedAsync(
        AssetQueryFilter filter, Guid? restrictToUnitId = null, bool canSeeStateSecret = true, Guid? actorUserId = null, CancellationToken ct = default)
    {
        var page = Math.Max(1, filter.Page);
        var pageSize = Math.Clamp(filter.PageSize, 5, 200);
        var list = await BuildSortedBatchSummariesAsync(filter, restrictToUnitId, canSeeStateSecret, actorUserId, ct);
        var paged = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var (vouchers, years) = await GetFilterFacetsAsync(restrictToUnitId, canSeeStateSecret, ct);
        var totalPages = Math.Max(1, (int)Math.Ceiling(list.Count / (double)pageSize));

        return new PagedAssetsResponse<AssetBatchSummaryDto>(paged, list.Count, page, pageSize, totalPages, vouchers, years);
    }

    public Task<List<AssetBatchSummaryDto>> ExportAssetBatchesAsync(
        AssetQueryFilter filter, Guid? restrictToUnitId = null, bool canSeeStateSecret = true, Guid? actorUserId = null, CancellationToken ct = default)
        => BuildSortedBatchSummariesAsync(filter, restrictToUnitId, canSeeStateSecret, actorUserId, ct);

    private async Task<List<AssetBatchSummaryDto>> BuildSortedBatchSummariesAsync(
        AssetQueryFilter filter, Guid? restrictToUnitId, bool canSeeStateSecret, Guid? actorUserId, CancellationToken ct)
    {
        var query = await BuildFilteredAssetQueryAsync(filter, restrictToUnitId, canSeeStateSecret, actorUserId, ct);
        var allFiltered = await query.ToListAsync(ct);
        if (HasNonAsciiTextFilter(filter))
            allFiltered = ApplyNonAsciiTextFilters(allFiltered, filter).ToList();

        // Total instances globally per BatchCode (for x/y column, e.g. 1/1 or 12/15)
        var totalsQuery = db.Assets.AsQueryable();
        if (!canSeeStateSecret)
            totalsQuery = totalsQuery.Where(a => !a.IsStateSecret);
        var batchTotals = await totalsQuery
            .GroupBy(a => a.BatchCode ?? a.AssetCode)
            .Select(g => new { Code = g.Key, Total = g.Count() })
            .ToDictionaryAsync(x => x.Code, x => x.Total, StringComparer.OrdinalIgnoreCase, ct);

        var grouped = allFiltered
            .GroupBy(a => new { Key = a.BatchCode ?? a.AssetCode, a.ManagingUnitId })
            .Select(g =>
            {
                var first = g.OrderBy(x => x.InstanceNo).ThenBy(x => x.AssetCode).First();
                var totalInBatch = Math.Max(first.BatchTotalQuantity, batchTotals.GetValueOrDefault(g.Key.Key, g.Count()));
                return new AssetBatchSummaryDto(
                    g.Key.Key,
                    first.Name,
                    first.Model.CategoryId,
                    first.Model.Category.Name,
                    first.AssetClass,
                    first.ReceiptVoucherNo,
                    first.PurchaseYear ?? first.PutInUseDate?.Year,
                    first.ManagingUnitId,
                    first.ManagingUnit.Name,
                    g.Count(),
                    totalInBatch,
                    first.OriginalCost,
                    g.Sum(x => x.OriginalCost),
                    first.Id);
            });

        var isDesc = string.Equals(filter.SortDir, "desc", StringComparison.OrdinalIgnoreCase);
        grouped = (filter.SortBy?.ToLowerInvariant()) switch
        {
            "code" => isDesc ? grouped.OrderByDescending(b => b.BatchCode) : grouped.OrderBy(b => b.BatchCode),
            "cost" => isDesc ? grouped.OrderByDescending(b => b.UnitPrice) : grouped.OrderBy(b => b.UnitPrice),
            "year" => isDesc ? grouped.OrderByDescending(b => b.PurchaseYear ?? 0).ThenByDescending(b => b.BatchCode) : grouped.OrderBy(b => b.PurchaseYear ?? 0).ThenBy(b => b.BatchCode),
            "qty" => isDesc ? grouped.OrderByDescending(b => b.QuantityInUnit) : grouped.OrderBy(b => b.QuantityInUnit),
            _ => isDesc ? grouped.OrderByDescending(b => b.Name).ThenByDescending(b => b.BatchCode) : grouped.OrderBy(b => b.Name).ThenBy(b => b.BatchCode)
        };

        return grouped.ToList();
    }

    public async Task<CreateAssetBatchResult> CreateAssetBatchAsync(Guid actorId, CreateAssetBatchRequest req, CancellationToken ct = default)
    {
        var batchCode = req.BatchCode.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(batchCode) || string.IsNullOrWhiteSpace(req.Name))
            throw new DomainException("BATCH_INVALID_INPUT", "Mã lô tài sản và Tên tài sản là bắt buộc.", 400);
        if (req.Quantity is < 1 or > 200)
            throw new DomainException("BATCH_INVALID_QTY", "Số lượng nhập theo lô phải từ 1 đến 200 thiết bị.", 400);
        if (req.UnitPrice < 0 || req.UnitPrice >= MaxMonetaryAmount)
            throw new DomainException("INVALID_COST", "Đơn giá tài sản phải từ 0 đến dưới 10.000.000.000.000.000 VNĐ.", 400);

        var model = await db.AssetModels.Include(m => m.Category).FirstOrDefaultAsync(m => m.Id == req.ModelId, ct)
            ?? throw new DomainException("MODEL_NOT_FOUND", "Không tìm thấy dòng thiết bị (AssetModel).", 404);

        var htUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Code == "P_HTCNTT", ct)
            ?? await db.OrganizationUnits.FirstAsync(ct);
        Location? warehouse;
        if (req.WarehouseLocationId.HasValue)
        {
            warehouse = await db.Locations.FirstOrDefaultAsync(l => l.Id == req.WarehouseLocationId.Value, ct)
                ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy kho nhập tài sản.", 404);
        }
        else
        {
            warehouse = await db.Locations.FirstOrDefaultAsync(l => l.LocationType == LocationType.WAREHOUSE, ct);
        }

        var unitPrice = req.UnitPrice;
        var depRate = req.DepreciationRate ?? model.Category.DefaultDepreciationRate;
        if (depRate < 0 || depRate > 100)
            throw new DomainException("INVALID_DEPRECIATION_RATE", "Tỷ lệ hao mòn/khấu hao phải nằm trong khoảng 0% đến 100%.", 400);

        var voucher = string.IsNullOrWhiteSpace(req.ReceiptVoucherNo) ? null : req.ReceiptVoucherNo.Trim().ToUpperInvariant();
        var year = req.PurchaseYear ?? DateTime.UtcNow.Year;
        var digits = req.Quantity >= 100 ? "D3" : "D2";

        var createdIds = new List<Guid>();
        var candidateCodes = Enumerable.Range(1, req.Quantity)
            .Select(i => req.Quantity == 1 ? batchCode : $"{batchCode}.{i.ToString(digits)}")
            .ToList();

        string? conflict;
        if (candidateCodes.All(IsAscii))
        {
            var lowerCandidates = candidateCodes.Select(c => c.ToLowerInvariant()).ToList();
            conflict = await db.Assets
                .Where(a => lowerCandidates.Contains(a.AssetCode.ToLower()))
                .Select(a => a.AssetCode)
                .FirstOrDefaultAsync(ct);
        }
        else
        {
            var lengths = candidateCodes.Select(c => c.Length).Distinct().ToList();
            var existingWithSameLengths = await db.Assets
                .Where(a => lengths.Contains(a.AssetCode.Length))
                .Select(a => a.AssetCode)
                .ToListAsync(ct);
            var candidateSet = candidateCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
            conflict = existingWithSameLengths.FirstOrDefault(candidateSet.Contains);
        }
        if (conflict is not null)
            throw new DomainException("ASSET_DUPLICATE_CODE", $"Mã phiên bản '{conflict}' đã tồn tại trong hệ thống.", 409);

        await db.ExecuteInTransactionAsync(async token =>
        {
            var isPhysicalOnly = req.IsPhysicalInventoryOnly || model.Category.AssetClass == AssetClass.NATURAL_RESOURCE;
            for (var i = 1; i <= req.Quantity; i++)
            {
                var code = candidateCodes[i - 1];
                var asset = new Asset
                {
                    AssetCode = code,
                    BatchCode = batchCode,
                    InstanceNo = i,
                    BatchTotalQuantity = req.Quantity,
                    ReceiptVoucherNo = voucher,
                    PurchaseYear = year,
                    QrCode = $"NTU-QR-{code}",
                    Name = req.Name.Trim(),
                    ModelId = model.Id,
                    AssetClass = model.Category.AssetClass,
                    Status = AssetStatus.IN_STOCK, // BR-02 bắt buộc nhập kho
                    FundingSource = req.FundingSource,
                    UsagePurpose = req.UsagePurpose,
                    ManagingUnitId = htUnit.Id,
                    HomeLocationId = warehouse?.Id,
                    CurrentLocationId = warehouse?.Id,
                    OriginalCost = unitPrice,
                    DepreciationRate = isPhysicalOnly ? 0 : depRate,
                    AccumulatedDepreciation = 0,
                    RemainingValue = unitPrice,
                    IsStateSecret = req.IsStateSecret,
                    IsPhysicalInventoryOnly = isPhysicalOnly,
                    IsPendingAccountingValuation = !isPhysicalOnly && (req.IsPendingAccountingValuation || unitPrice == 0),
                    CustomSpecsJson = ParseJsonOrDefault(req.CustomSpecsJson)
                };
                db.Add(asset);
                createdIds.Add(asset.Id);
            }

            audit.StageLog("Asset", createdIds[0], "CREATE_ASSET_BATCH_IN_STOCK", actorId,
                after: new { BatchCode = batchCode, Quantity = req.Quantity, First = candidateCodes.First(), Last = candidateCodes.Last(), ReceiptVoucherNo = voucher, PurchaseYear = year, UnitPrice = unitPrice },
                documentRefNo: voucher ?? batchCode);
            await db.SaveChangesAsync(token);
        }, ct);

        var saved = await QueryAssetsWithIncludes()
            .Where(a => createdIds.Contains(a.Id))
            .OrderBy(a => a.InstanceNo)
            .ToListAsync(ct);

        return new CreateAssetBatchResult(batchCode, saved.Count, candidateCodes.First(), candidateCodes.Last(), saved.Select(MapAsset).ToList());
    }

    private async Task<(List<string> Vouchers, List<int> Years)> GetFilterFacetsAsync(Guid? restrictToUnitId, bool canSeeStateSecret, CancellationToken ct)
    {
        var query = db.Assets.AsQueryable();
        if (!canSeeStateSecret)
            query = query.Where(a => !a.IsStateSecret);
        if (restrictToUnitId.HasValue)
        {
            var allowedUnits = await GetUnitSubtreeIdsAsync(restrictToUnitId.Value, ct);
            query = query.Where(a => allowedUnits.Contains(a.ManagingUnitId));
        }

        var vouchers = await query
            .Where(a => a.ReceiptVoucherNo != null && a.ReceiptVoucherNo != "")
            .Select(a => a.ReceiptVoucherNo!)
            .Distinct()
            .OrderBy(v => v)
            .ToListAsync(ct);

        var years = await query
            .Select(a => a.PurchaseYear ?? (a.PutInUseDate.HasValue ? a.PutInUseDate.Value.Year : a.CreatedAt.Year))
            .Distinct()
            .OrderByDescending(y => y)
            .ToListAsync(ct);

        return (vouchers, years);
    }

    public async Task<AssetDetailDto> GetAssetDetailAsync(
        Guid id, Guid? restrictToUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var asset = await QueryAssetsWithIncludes().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_STATE_SECRET_FORBIDDEN", "Bạn không có quyền truy cập tài sản thuộc danh mục bí mật nhà nước.", 403);

        if (restrictToUnitId.HasValue)
        {
            var allowedUnits = await GetUnitSubtreeIdsAsync(restrictToUnitId.Value, ct);
            if (!allowedUnits.Contains(asset.ManagingUnitId))
                throw new DomainException("ASSET_UNIT_FORBIDDEN", "Bạn không có quyền xem tài sản thuộc đơn vị khác.", 403);
        }

        var docs = await db.AssetDocuments
            .Include(d => d.PhysicalArchiveUnit)
            .Where(d => d.AssetId == id)
            .OrderByDescending(d => d.CreatedAt)
            .Select(d => new AssetDocumentDto(
                d.Id, d.DocType, d.FileName, d.FileUrl, d.PhysicalArchiveUnitId,
                d.PhysicalArchiveUnit.Name, d.ArchiveLocationNote, d.CreatedAt))
            .ToListAsync(ct);

        var revals = await db.AssetRevaluations
            .Include(r => r.ApprovedBy)
            .Where(r => r.AssetId == id)
            .OrderByDescending(r => r.RevaluedAt)
            .Select(r => new AssetRevaluationDto(
                r.Id, r.Reason, r.OldOriginalCost, r.NewOriginalCost, r.DecisionNo,
                r.Note, r.ApprovedBy.FullName, r.RevaluedAt))
            .ToListAsync(ct);

        return new AssetDetailDto(MapAsset(asset), docs, revals);
    }

    public async Task<AssetDto> GetByQrCodeAsync(
        string qrCode, Guid? restrictToUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var normalized = qrCode.Trim();
        Asset? asset;
        if (IsAscii(normalized))
        {
            var lower = normalized.ToLowerInvariant();
            asset = await QueryAssetsWithIncludes()
                .FirstOrDefaultAsync(a => a.QrCode.ToLower() == lower || a.AssetCode.ToLower() == lower, ct);
        }
        else
        {
            var len = normalized.Length;
            var candidates = await QueryAssetsWithIncludes()
                .Where(a => a.QrCode.Length == len || a.AssetCode.Length == len)
                .ToListAsync(ct);
            asset = candidates.FirstOrDefault(a =>
                string.Equals(a.QrCode, normalized, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(a.AssetCode, normalized, StringComparison.OrdinalIgnoreCase));
        }

        if (asset is null)
            throw new DomainException("ASSET_NOT_FOUND", $"Không tìm thấy tài sản với mã QR '{qrCode}'.", 404);

        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_STATE_SECRET_FORBIDDEN", "Bạn không có quyền truy cập tài sản thuộc danh mục bí mật nhà nước.", 403);

        if (restrictToUnitId.HasValue)
        {
            var allowedUnits = await GetUnitSubtreeIdsAsync(restrictToUnitId.Value, ct);
            if (!allowedUnits.Contains(asset.ManagingUnitId))
                throw new DomainException("ASSET_UNIT_FORBIDDEN", "Bạn không có quyền xem tài sản thuộc đơn vị khác.", 403);
        }

        return MapAsset(asset);
    }

    /// <summary>
    /// BR-02 (Điều 17.6): Mọi tài sản mới mua sắm/tiếp nhận phải nhập kho với trạng thái IN_STOCK trước khi cấp phát.
    /// </summary>
    public async Task<AssetDto> CreateAssetInStockAsync(Guid actorId, CreateAssetRequest req, CancellationToken ct = default)
    {
        var code = req.AssetCode.Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(req.Name))
            throw new DomainException("ASSET_INVALID_INPUT", "Mã tài sản và Tên tài sản là bắt buộc.", 400);
        if (req.OriginalCost < 0 || req.OriginalCost >= MaxMonetaryAmount)
            throw new DomainException("INVALID_COST", "Nguyên giá tài sản phải từ 0 đến dưới 10.000.000.000.000.000 VNĐ.", 400);

        bool duplicateCode;
        if (IsAscii(code))
        {
            var codeLower = code.ToLowerInvariant();
            duplicateCode = await db.Assets.AnyAsync(a => a.AssetCode.ToLower() == codeLower, ct);
        }
        else
        {
            var existingCodes = await db.Assets
                .Where(a => a.AssetCode.Length == code.Length)
                .Select(a => a.AssetCode)
                .ToListAsync(ct);
            duplicateCode = existingCodes.Any(c => string.Equals(c, code, StringComparison.OrdinalIgnoreCase));
        }
        if (duplicateCode)
            throw new DomainException("ASSET_DUPLICATE_CODE", $"Mã tài sản '{code}' đã tồn tại.", 409);

        var model = await db.AssetModels.Include(m => m.Category).FirstOrDefaultAsync(m => m.Id == req.ModelId, ct)
            ?? throw new DomainException("MODEL_NOT_FOUND", "Không tìm thấy dòng thiết bị (AssetModel).", 404);

        if (req.ReplacesAssetId.HasValue && !await db.Assets.AnyAsync(a => a.Id == req.ReplacesAssetId.Value, ct))
            throw new DomainException("REPLACES_ASSET_NOT_FOUND", "Không tìm thấy tài sản gốc được thay thế (ReplacesAssetId).", 404);

        var htUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Code == "P_HTCNTT", ct)
            ?? await db.OrganizationUnits.FirstAsync(ct);

        Location? warehouse;
        if (req.WarehouseLocationId.HasValue)
        {
            warehouse = await db.Locations.FirstOrDefaultAsync(l => l.Id == req.WarehouseLocationId.Value, ct)
                ?? throw new DomainException("LOCATION_NOT_FOUND", "Không tìm thấy kho nhập tài sản.", 404);
        }
        else
        {
            warehouse = await db.Locations.FirstOrDefaultAsync(l => l.LocationType == LocationType.WAREHOUSE, ct);
        }

        var cost = req.OriginalCost;
        var depRate = req.DepreciationRate ?? model.Category.DefaultDepreciationRate;
        if (depRate < 0 || depRate > 100)
            throw new DomainException("INVALID_DEPRECIATION_RATE", "Tỷ lệ hao mòn/khấu hao phải nằm trong khoảng 0% đến 100%.", 400);

        var isPhysicalOnly = req.IsPhysicalInventoryOnly || model.Category.AssetClass == AssetClass.NATURAL_RESOURCE;

        var asset = new Asset
        {
            AssetCode = code,
            QrCode = $"NTU-QR-{code}",
            Name = req.Name.Trim(),
            ModelId = model.Id,
            AssetClass = model.Category.AssetClass,
            Status = AssetStatus.IN_STOCK, // BR-02 bắt buộc nhập kho
            FundingSource = req.FundingSource,
            UsagePurpose = req.UsagePurpose,
            ManagingUnitId = htUnit.Id,
            HomeLocationId = warehouse?.Id,
            CurrentLocationId = warehouse?.Id,
            OriginalCost = cost,
            DepreciationRate = isPhysicalOnly ? 0 : depRate,
            AccumulatedDepreciation = 0,
            RemainingValue = cost,
            InsurancePolicyNo = req.InsurancePolicyNo?.Trim(),
            InsuranceExpiry = req.InsuranceExpiry,
            IsStateSecret = req.IsStateSecret,
            IsPhysicalInventoryOnly = isPhysicalOnly,
            IsPendingAccountingValuation = !isPhysicalOnly && (req.IsPendingAccountingValuation || cost == 0),
            ReplacesAssetId = req.ReplacesAssetId,
            CustomSpecsJson = ParseJsonOrDefault(req.CustomSpecsJson)
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(asset);
            audit.StageLog("Asset", asset.Id, "CREATE_ASSET_IN_STOCK", actorId,
                after: new { asset.AssetCode, asset.QrCode, asset.Name, asset.Status, asset.OriginalCost, asset.FundingSource });
            await db.SaveChangesAsync(token);
        }, ct);

        var created = await QueryAssetsWithIncludes().FirstAsync(a => a.Id == asset.Id, ct);
        return MapAsset(created);
    }

    /// <summary>
    /// BR-15 (Điều 33): Cấm sửa trực tiếp cột OriginalCost sau khi đã vào sổ; phải đi qua nghiệp vụ Đánh giá lại.
    /// BR-07 (Điều 25.2): Cấm sửa đổi thông số cấu hình/bộ phận nếu tài sản đang ở trạng thái RECLAIMED.
    /// </summary>
    public async Task<AssetDto> UpdateAssetAsync(Guid actorId, Guid id, UpdateAssetRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            throw new DomainException("ASSET_INVALID_INPUT", "Tên tài sản là bắt buộc.", 400);

        var asset = await QueryAssetsWithIncludes().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.IsUnderLeaseOrJv && req.UsagePurpose != UsagePurpose.COMMERCIAL_LEASE_JV)
            throw new DomainException(
                "BR_05_LEASE_PURPOSE_LOCKED",
                "Không được phép thay đổi mục đích sử dụng của tài sản đang trong hợp đồng cho thuê, liên doanh, liên kết.",
                422);

        if (req.OriginalCostAttempt.HasValue && req.OriginalCostAttempt.Value != asset.OriginalCost)
            throw new DomainException(
                "BR_15_DIRECT_COST_EDIT_FORBIDDEN",
                "Không được phép sửa trực tiếp nguyên giá tài sản sau khi đã vào sổ. Phải lập phiếu Đánh giá lại tài sản theo Điều 33 QĐ 686/QĐ-ĐHNT.",
                422);

        if (!string.IsNullOrWhiteSpace(req.CustomSpecsJson))
        {
            var normalizedIncoming = NormalizeJson(req.CustomSpecsJson);
            var normalizedExisting = NormalizeJson(asset.CustomSpecsJson.RootElement.GetRawText());
            if (normalizedIncoming != normalizedExisting)
                asset.EnsureComponentModificationAllowed(); // BR-07
        }

        User? operatorUser = null;
        if (req.OperatorUserId.HasValue)
        {
            operatorUser = await db.Users.FirstOrDefaultAsync(u => u.Id == req.OperatorUserId.Value, ct)
                ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy cán bộ/KTV vận hành thiết bị.", 404);
            if (!operatorUser.IsActive)
                throw new DomainException("USER_INACTIVE", "Cán bộ/KTV vận hành thiết bị đang bị khóa tài khoản.", 422);
        }

        var before = new { asset.Name, asset.UsagePurpose, asset.IsStateSecret, asset.InsurancePolicyNo, asset.OperatorUserId };

        await db.ExecuteInTransactionAsync(async token =>
        {
            asset.Name = req.Name.Trim();
            asset.UsagePurpose = req.UsagePurpose;
            asset.InsurancePolicyNo = req.InsurancePolicyNo?.Trim();
            asset.InsuranceExpiry = req.InsuranceExpiry;
            asset.IsStateSecret = req.IsStateSecret;
            asset.OperatorUserId = operatorUser?.Id;
            asset.OperatorUser = operatorUser;
            if (!string.IsNullOrWhiteSpace(req.CustomSpecsJson))
                asset.CustomSpecsJson = ParseJsonOrDefault(req.CustomSpecsJson);
            asset.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("Asset", asset.Id, "UPDATE_ASSET", actorId,
                before: before,
                after: new { asset.Name, asset.UsagePurpose, asset.IsStateSecret, asset.InsurancePolicyNo, asset.OperatorUserId });
            await db.SaveChangesAsync(token);
        }, ct);

        return MapAsset(asset);
    }

    /// <summary>
    /// Xóa an toàn hồ sơ tài sản: chỉ cho phép xóa tài sản đang IN_STOCK và chưa phát sinh chứng từ/nghiệp vụ kế toán.
    /// </summary>
    public async Task DeleteAssetAsync(Guid actorId, Guid id, CancellationToken ct = default)
    {
        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.Status != AssetStatus.IN_STOCK)
            throw new DomainException("ASSET_DELETE_ONLY_IN_STOCK",
                "Chỉ được xóa hồ sơ tài sản khi đang trong kho (IN_STOCK) chưa cấp phát. Tài sản đã sử dụng phải thực hiện Thu hồi hoặc Thanh lý theo QĐ 686.", 422);

        var hasHistory =
            await db.TransferRequests.AnyAsync(t => t.AssetId == id, ct) ||
            await db.TransferMinuteItems.AnyAsync(i => i.AssetId == id, ct) ||
            await db.DisposalRequests.AnyAsync(d => d.AssetId == id, ct) ||
            await db.MaintenanceTickets.AnyAsync(m => m.AssetId == id, ct) ||
            await db.IncidentReports.AnyAsync(i => i.AssetId == id, ct) ||
            await db.AuditItems.AnyAsync(i => i.AssetId == id, ct) ||
            await db.AssetUsageLogs.AnyAsync(u => u.AssetId == id, ct) ||
            await db.GatePassLogs.AnyAsync(g => g.AssetId == id, ct) ||
            await db.ExploitationContracts.AnyAsync(c => c.AssetId == id, ct) ||
            await db.AssetRevaluations.AnyAsync(r => r.AssetId == id, ct) ||
            await db.LicenseAssignments.AnyAsync(l => l.AssetId == id, ct) ||
            await db.Assets.AnyAsync(a => a.ReplacesAssetId == id, ct);

        if (hasHistory)
            throw new DomainException("ASSET_HAS_HISTORY",
                "Không thể xóa tài sản đã phát sinh chứng từ điều chuyển, bảo trì, kiểm kê hoặc đánh giá lại.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            var docs = await db.AssetDocuments.Where(d => d.AssetId == id).ToListAsync(token);
            db.RemoveRange(docs);
            audit.StageLog("Asset", asset.Id, "DELETE_ASSET", actorId,
                before: new { asset.AssetCode, asset.Name, asset.OriginalCost, asset.Status });
            db.Remove(asset);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task DeleteDocumentAsync(Guid actorId, Guid assetId, Guid docId, CancellationToken ct = default)
    {
        var doc = await db.AssetDocuments.FirstOrDefaultAsync(d => d.Id == docId && d.AssetId == assetId, ct)
            ?? throw new DomainException("DOCUMENT_NOT_FOUND", "Không tìm thấy hồ sơ đính kèm.", 404);

        await db.ExecuteInTransactionAsync(async token =>
        {
            audit.StageLog("AssetDocument", doc.Id, "DELETE_ASSET_DOCUMENT", actorId,
                before: new { doc.AssetId, doc.DocType, doc.FileName });
            db.Remove(doc);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    /// <summary>
    /// BR-15 (Điều 33): Nghiệp vụ Đánh giá lại giá trị tài sản công.
    /// </summary>
    public async Task<AssetRevaluationDto> RevalueAssetAsync(
        Guid actorId, Guid assetId, CreateRevaluationRequest req, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(req.DecisionNo))
            throw new DomainException("DECISION_NO_REQUIRED", "Số quyết định đánh giá lại là bắt buộc.", 400);
        if (req.NewOriginalCost < 0 || req.NewOriginalCost >= MaxMonetaryAmount)
            throw new DomainException("INVALID_COST", "Nguyên giá đánh giá lại phải từ 0 đến dưới 10.000.000.000.000.000 VNĐ.", 400);

        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.Status is AssetStatus.LIQUIDATED or AssetStatus.DESTROYED or AssetStatus.WRITTEN_OFF)
            throw new DomainException(
                "ASSET_TERMINAL_STATUS",
                $"Không thể đánh giá lại tài sản đã ở trạng thái kết thúc ({asset.Status}).",
                422);

        var actor = await db.Users.FirstAsync(u => u.Id == actorId, ct);
        var oldCost = asset.OriginalCost;

        var reval = new AssetRevaluation
        {
            AssetId = asset.Id,
            Reason = req.Reason,
            OldOriginalCost = oldCost,
            NewOriginalCost = req.NewOriginalCost,
            DecisionNo = req.DecisionNo.Trim(),
            Note = req.Note?.Trim(),
            ApprovedById = actorId,
            RevaluedAt = DateTimeOffset.UtcNow
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            asset.ApplyRevaluation(req.NewOriginalCost);
            db.Add(reval);
            audit.StageLog("Asset", asset.Id, "REVALUE_ASSET", actorId,
                before: new { OriginalCost = oldCost },
                after: new { OriginalCost = req.NewOriginalCost, Reason = req.Reason.ToString(), req.DecisionNo },
                documentRefNo: reval.DecisionNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return new AssetRevaluationDto(
            reval.Id, reval.Reason, reval.OldOriginalCost, reval.NewOriginalCost,
            reval.DecisionNo, reval.Note, actor.FullName, reval.RevaluedAt);
    }

    /// <summary>
    /// BR-22 (Điều 35.1): Đính kèm hồ sơ số hóa bắt buộc truy vết đơn vị lưu bản cứng gốc.
    /// </summary>
    public async Task<AssetDocumentDto> AddDocumentAsync(
        Guid actorId, Guid assetId, AddAssetDocumentRequest req,
        Guid? restrictToUnitId = null, bool canSeeStateSecret = true, CancellationToken ct = default)
    {
        var asset = await db.Assets.FirstOrDefaultAsync(a => a.Id == assetId, ct)
            ?? throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (asset.IsStateSecret && !canSeeStateSecret)
            throw new DomainException("ASSET_NOT_FOUND", "Không tìm thấy tài sản.", 404);

        if (restrictToUnitId.HasValue)
        {
            var allowedUnits = await GetUnitSubtreeIdsAsync(restrictToUnitId.Value, ct);
            if (!allowedUnits.Contains(asset.ManagingUnitId))
                throw new DomainException("ASSET_UNIT_FORBIDDEN", "Bạn không có quyền đính kèm hồ sơ cho tài sản thuộc đơn vị khác.", 403);
        }

        var archiveUnit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == req.PhysicalArchiveUnitId, ct)
            ?? throw new DomainException("BR_22_ARCHIVE_UNIT_REQUIRED", "Bắt buộc chọn đơn vị đang lưu giữ hồ sơ giấy gốc (Điều 35.1 QĐ 686).", 400);

        var safeFileUrl = ValidateSafeFileUrl(req.FileUrl);
        var doc = new AssetDocument
        {
            AssetId = assetId,
            DocType = req.DocType.Trim().ToUpperInvariant(),
            FileName = req.FileName.Trim(),
            FileUrl = safeFileUrl,
            PhysicalArchiveUnitId = archiveUnit.Id,
            ArchiveLocationNote = req.ArchiveLocationNote?.Trim(),
            UploadedById = actorId
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(doc);
            audit.StageLog("AssetDocument", doc.Id, "ADD_ASSET_DOCUMENT", actorId,
                after: new { assetId, doc.DocType, doc.FileName, PhysicalArchiveUnit = archiveUnit.Code });
            await db.SaveChangesAsync(token);
        }, ct);

        return new AssetDocumentDto(
            doc.Id, doc.DocType, doc.FileName, doc.FileUrl, archiveUnit.Id,
            archiveUnit.Name, doc.ArchiveLocationNote, doc.CreatedAt);
    }

    /// <summary>
    /// WF-10 (Điều 7.3): Bulk Import hàng loạt tài sản từ phần mềm quản lý hiện hành của Trường ĐH Nha Trang.
    /// </summary>
    public async Task<BulkImportAssetsResult> BulkImportAssetsAsync(Guid actorId, Stream excelStream, CancellationToken ct = default)
    {
        var rows = await excelImport.ParseAssetsExcelAsync(excelStream, ct);
        var errors = new List<BulkImportErrorItem>();
        var createdCount = 0;
        var pendingValuationCount = 0;

        var modelsByCode = await db.AssetModels.Include(m => m.Category).ToDictionaryAsync(m => m.Code.ToUpperInvariant(), StringComparer.OrdinalIgnoreCase, ct);
        var unitsByCode = await db.OrganizationUnits.ToDictionaryAsync(u => u.Code.ToUpperInvariant(), StringComparer.OrdinalIgnoreCase, ct);
        var locsByCode = await db.Locations.ToDictionaryAsync(l => l.Code.ToUpperInvariant(), StringComparer.OrdinalIgnoreCase, ct);
        var existingCodes = (await db.Assets.Select(a => a.AssetCode).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        var pendingAdds = new List<(Asset Asset, string UnitCode)>();

        foreach (var row in rows)
        {
            var code = row.AssetCode.Trim().ToUpperInvariant();
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(row.Name))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Thiếu Mã tài sản hoặc Tên tài sản."));
                continue;
            }
            if (existingCodes.Contains(code))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Trùng mã tài sản '{code}'."));
                continue;
            }
            if (!modelsByCode.TryGetValue(row.ModelCode.Trim().ToUpperInvariant(), out var model))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Không tìm thấy mã Model '{row.ModelCode}'."));
                continue;
            }
            if (!unitsByCode.TryGetValue(row.UnitCode.Trim().ToUpperInvariant(), out var unit))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Không tìm thấy mã Đơn vị '{row.UnitCode}'."));
                continue;
            }

            Location? loc = null;
            if (!string.IsNullOrWhiteSpace(row.LocationCode))
            {
                if (!locsByCode.TryGetValue(row.LocationCode.Trim().ToUpperInvariant(), out loc))
                {
                    errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Không tìm thấy mã Địa điểm/Phòng '{row.LocationCode}'."));
                    continue;
                }
            }

            if (!Enum.TryParse<FundingSource>(row.FundingSource.Trim(), true, out var funding) || !Enum.IsDefined(funding))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Nguồn hình thành '{row.FundingSource}' không hợp lệ."));
                continue;
            }

            if (!Enum.TryParse<UsagePurpose>(row.UsagePurpose.Trim(), true, out var purpose) || !Enum.IsDefined(purpose))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Mục đích sử dụng '{row.UsagePurpose}' không hợp lệ."));
                continue;
            }

            if (row.OriginalCost.HasValue && (row.OriginalCost.Value < 0 || row.OriginalCost.Value >= MaxMonetaryAmount))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Nguyên giá phải từ 0 đến dưới 10.000.000.000.000.000 VNĐ."));
                continue;
            }

            var isPhysicalOnly = model.Category.AssetClass == AssetClass.NATURAL_RESOURCE;
            var depRate = isPhysicalOnly ? 0m : model.Category.DefaultDepreciationRate;
            if (depRate < 0 || depRate > 100)
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Tỷ lệ hao mòn/khấu hao mặc định của danh mục không hợp lệ."));
                continue;
            }

            JsonDocument specsDoc;
            try
            {
                specsDoc = ParseJsonOrDefault(row.CustomSpecsJson);
            }
            catch (DomainException ex)
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, ex.Message));
                continue;
            }

            var cost = row.OriginalCost ?? 0m;
            var isPendingVal = !isPhysicalOnly && (!row.OriginalCost.HasValue || row.OriginalCost.Value <= 0);
            if (isPendingVal) pendingValuationCount++;

            var status = loc is not null && loc.LocationType != LocationType.WAREHOUSE
                ? AssetStatus.IN_USE
                : AssetStatus.IN_STOCK;

            var asset = new Asset
            {
                AssetCode = code,
                QrCode = $"NTU-QR-{code}",
                Name = row.Name.Trim(),
                ModelId = model.Id,
                AssetClass = model.Category.AssetClass,
                Status = status,
                FundingSource = funding,
                UsagePurpose = purpose,
                ManagingUnitId = unit.Id,
                HomeLocationId = loc?.Id,
                CurrentLocationId = loc?.Id,
                OriginalCost = cost,
                DepreciationRate = depRate,
                AccumulatedDepreciation = 0,
                RemainingValue = cost,
                PutInUseDate = row.PutInUseDate,
                NextMaintenanceDueDate = model.MaintenanceIntervalDays.HasValue && row.PutInUseDate.HasValue
                    ? row.PutInUseDate.Value.AddDays(model.MaintenanceIntervalDays.Value)
                    : null,
                IsStateSecret = row.IsStateSecret,
                IsPhysicalInventoryOnly = isPhysicalOnly,
                IsPendingAccountingValuation = isPendingVal,
                CustomSpecsJson = specsDoc
            };

            pendingAdds.Add((asset, unit.Code));
            existingCodes.Add(code);
            createdCount++;
        }

        if (pendingAdds.Count > 0)
        {
            await db.ExecuteInTransactionAsync(async token =>
            {
                foreach (var (asset, unitCode) in pendingAdds)
                {
                    db.Add(asset);
                    audit.StageLog("Asset", asset.Id, "BULK_IMPORT_LEGACY_ASSET", actorId,
                        after: new { asset.AssetCode, asset.Name, Unit = unitCode, asset.OriginalCost, asset.IsPendingAccountingValuation });
                }
                await db.SaveChangesAsync(token);
            }, ct);
        }

        return new BulkImportAssetsResult(rows.Count, createdCount, pendingValuationCount, errors.Count, errors);
    }

    public byte[] GetAssetImportTemplate() => excelImport.GenerateAssetImportTemplate();

    public IQueryable<Asset> QueryAssetsWithIncludes() =>
        db.Assets
            .Include(a => a.Model).ThenInclude(m => m.Category)
            .Include(a => a.ManagingUnit)
            .Include(a => a.HomeLocation)
            .Include(a => a.CurrentLocation).ThenInclude(l => l!.CustodianUser)
            .Include(a => a.AssignedUser)
            .Include(a => a.OperatorUser);

    public async Task<HashSet<Guid>> GetUnitSubtreeIdsAsync(Guid rootUnitId, CancellationToken ct)
    {
        var allUnits = await db.OrganizationUnits.Select(u => new { u.Id, u.ParentUnitId }).ToListAsync(ct);
        var result = new HashSet<Guid> { rootUnitId };
        var queue = new Queue<Guid>();
        queue.Enqueue(rootUnitId);
        while (queue.Count > 0)
        {
            var curr = queue.Dequeue();
            foreach (var child in allUnits.Where(u => u.ParentUnitId == curr))
            {
                if (result.Add(child.Id)) queue.Enqueue(child.Id);
            }
        }
        return result;
    }

    public static AssetDto MapAsset(Asset a) =>
        new(
            a.Id, a.AssetCode, a.QrCode, a.Name,
            a.ModelId, a.Model.Code, a.Model.Name,
            a.Model.CategoryId, a.Model.Category.Name, a.Model.Category.IsBuildingOrFacility,
            a.AssetClass, a.Status, a.FundingSource, a.UsagePurpose,
            a.ManagingUnitId, a.ManagingUnit.Code, a.ManagingUnit.Name,
            a.HomeLocationId, a.HomeLocation?.Name,
            a.CurrentLocationId, a.CurrentLocation?.Name,
            a.AssignedUserId, a.AssignedUser?.FullName,
            a.OriginalCost, a.DepreciationRate, a.AccumulatedDepreciation, a.RemainingValue,
            a.PutInUseDate, a.NextMaintenanceDueDate,
            a.InsurancePolicyNo, a.InsuranceExpiry,
            a.IsStateSecret, a.IsUnderLeaseOrJv, a.IsPhysicalInventoryOnly, a.IsPendingAccountingValuation,
            a.ReplacesAssetId, a.CustomSpecsJson.RootElement.GetRawText(), a.CreatedAt,
            a.BatchCode ?? a.AssetCode, a.InstanceNo, a.BatchTotalQuantity, a.ReceiptVoucherNo, a.PurchaseYear,
            a.OperatorUserId, a.OperatorUser?.FullName);

    private static JsonDocument ParseJsonOrDefault(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return JsonDocument.Parse("{}");
        try { return JsonDocument.Parse(raw); }
        catch { throw new DomainException("INVALID_JSON", "Thông số kỹ thuật JSON không hợp lệ.", 400); }
    }

    private static bool IsAscii(string value) => value.All(c => c < 128);

    private static bool HasNonAsciiTextFilter(AssetQueryFilter filter) =>
        (!string.IsNullOrWhiteSpace(filter.Search) && !IsAscii(filter.Search.Trim())) ||
        (!string.IsNullOrWhiteSpace(filter.BatchCode) && !IsAscii(filter.BatchCode.Trim())) ||
        (!string.IsNullOrWhiteSpace(filter.ReceiptVoucherNo) && !IsAscii(filter.ReceiptVoucherNo.Trim()));

    private static IEnumerable<Asset> ApplyNonAsciiTextFilters(IEnumerable<Asset> source, AssetQueryFilter filter)
    {
        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var s = filter.Search.Trim();
            if (!IsAscii(s))
            {
                source = source.Where(a =>
                    a.AssetCode.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                    (a.BatchCode is not null && a.BatchCode.Contains(s, StringComparison.OrdinalIgnoreCase)) ||
                    a.QrCode.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                    a.Name.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                    (a.ReceiptVoucherNo is not null && a.ReceiptVoucherNo.Contains(s, StringComparison.OrdinalIgnoreCase)));
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.BatchCode))
        {
            var bc = filter.BatchCode.Trim();
            if (!IsAscii(bc))
            {
                source = source.Where(a =>
                    (a.BatchCode is not null && string.Equals(a.BatchCode, bc, StringComparison.OrdinalIgnoreCase)) ||
                    string.Equals(a.AssetCode, bc, StringComparison.OrdinalIgnoreCase));
            }
        }

        if (!string.IsNullOrWhiteSpace(filter.ReceiptVoucherNo))
        {
            var rv = filter.ReceiptVoucherNo.Trim();
            if (!IsAscii(rv))
            {
                source = source.Where(a =>
                    a.ReceiptVoucherNo is not null && string.Equals(a.ReceiptVoucherNo, rv, StringComparison.OrdinalIgnoreCase));
            }
        }

        return source;
    }

    private static string NormalizeJson(string raw)
    {
        try
        {
            using var doc = JsonDocument.Parse(raw);
            return JsonSerializer.Serialize(doc.RootElement);
        }
        catch
        {
            return raw.Trim();
        }
    }

    private static string ValidateSafeFileUrl(string raw)
    {
        var trimmed = raw.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new DomainException("INVALID_FILE_URL", "Đường dẫn tài liệu không được để trống.", 400);

        if (trimmed.StartsWith("/", StringComparison.Ordinal) && !trimmed.StartsWith("//", StringComparison.Ordinal))
            return trimmed;

        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp))
            return trimmed;

        throw new DomainException("INVALID_FILE_URL", "Đường dẫn tài liệu chỉ chấp nhận http://, https:// hoặc đường dẫn tương đối bắt đầu bằng '/'.", 400);
    }
}
