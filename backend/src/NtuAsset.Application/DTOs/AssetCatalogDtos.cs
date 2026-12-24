using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

public sealed record AssetCategoryDto(
    Guid Id,
    string Code,
    string Name,
    AssetClass AssetClass,
    bool IsBuildingOrFacility,
    decimal DefaultDepreciationRate,
    int DefaultUsefulLifeMonths,
    string SpecSchemaJson);

public sealed record CreateCategoryRequest(
    string Code,
    string Name,
    AssetClass AssetClass,
    bool IsBuildingOrFacility,
    decimal DefaultDepreciationRate,
    int DefaultUsefulLifeMonths,
    string? SpecSchemaJson);

public sealed record UpdateCategoryRequest(
    string Name,
    AssetClass AssetClass,
    bool IsBuildingOrFacility,
    decimal DefaultDepreciationRate,
    int DefaultUsefulLifeMonths,
    string? SpecSchemaJson);

public sealed record QuotaStandardDto(
    Guid Id,
    string Code,
    string Name,
    QuotaCategory QuotaCategory,
    Guid AssetCategoryId,
    string AssetCategoryName,
    int MaxQuantityPerUnit,
    decimal MaxUnitPrice,
    WorkflowStatus ApprovalStatus);

public sealed record CreateQuotaRequest(
    string Code,
    string Name,
    QuotaCategory QuotaCategory,
    Guid AssetCategoryId,
    int MaxQuantityPerUnit,
    decimal MaxUnitPrice);

public sealed record UpdateQuotaRequest(
    string Name,
    QuotaCategory QuotaCategory,
    Guid AssetCategoryId,
    int MaxQuantityPerUnit,
    decimal MaxUnitPrice);

public sealed record AssetModelDto(
    Guid Id,
    string Code,
    string Name,
    Guid CategoryId,
    string CategoryName,
    AssetClass AssetClass,
    bool IsBuildingOrFacility,
    string Manufacturer,
    int? MaintenanceIntervalDays,
    string DefaultSpecsJson);

public sealed record CreateModelRequest(
    string Code,
    string Name,
    Guid CategoryId,
    string Manufacturer,
    int? MaintenanceIntervalDays,
    string? DefaultSpecsJson);

public sealed record UpdateModelRequest(
    string Name,
    Guid CategoryId,
    string Manufacturer,
    int? MaintenanceIntervalDays,
    string? DefaultSpecsJson);

public sealed record AssetDocumentDto(
    Guid Id,
    string DocType,
    string FileName,
    string FileUrl,
    Guid PhysicalArchiveUnitId,
    string PhysicalArchiveUnitName,
    string? ArchiveLocationNote,
    DateTimeOffset CreatedAt);

public sealed record AddAssetDocumentRequest(
    string DocType,
    string FileName,
    string FileUrl,
    Guid PhysicalArchiveUnitId,
    string? ArchiveLocationNote);

public sealed record AssetRevaluationDto(
    Guid Id,
    RevaluationReason Reason,
    decimal OldOriginalCost,
    decimal NewOriginalCost,
    string DecisionNo,
    string? Note,
    string ApprovedByName,
    DateTimeOffset RevaluedAt);

public sealed record CreateRevaluationRequest(
    RevaluationReason Reason,
    decimal NewOriginalCost,
    string DecisionNo,
    string? Note);

public sealed record AssetDto(
    Guid Id,
    string AssetCode,
    string QrCode,
    string Name,
    Guid ModelId,
    string ModelCode,
    string ModelName,
    Guid CategoryId,
    string CategoryName,
    bool IsBuildingOrFacility,
    AssetClass AssetClass,
    AssetStatus Status,
    FundingSource FundingSource,
    UsagePurpose UsagePurpose,
    Guid ManagingUnitId,
    string ManagingUnitCode,
    string ManagingUnitName,
    Guid? HomeLocationId,
    string? HomeLocationName,
    Guid? CurrentLocationId,
    string? CurrentLocationName,
    Guid? AssignedUserId,
    string? AssignedUserName,
    decimal OriginalCost,
    decimal DepreciationRate,
    decimal AccumulatedDepreciation,
    decimal RemainingValue,
    DateOnly? PutInUseDate,
    DateOnly? NextMaintenanceDueDate,
    string? InsurancePolicyNo,
    DateOnly? InsuranceExpiry,
    bool IsStateSecret,
    bool IsUnderLeaseOrJv,
    bool IsPhysicalInventoryOnly,
    bool IsPendingAccountingValuation,
    Guid? ReplacesAssetId,
    string CustomSpecsJson,
    DateTimeOffset CreatedAt,
    string? BatchCode = null,
    int InstanceNo = 1,
    int BatchTotalQuantity = 1,
    string? ReceiptVoucherNo = null,
    int? PurchaseYear = null,
    Guid? OperatorUserId = null,
    string? OperatorUserName = null);

public sealed record AssetBatchSummaryDto(
    string BatchCode,
    string Name,
    Guid CategoryId,
    string CategoryName,
    AssetClass AssetClass,
    string? ReceiptVoucherNo,
    int? PurchaseYear,
    Guid ManagingUnitId,
    string ManagingUnitName,
    int QuantityInUnit,
    int TotalQuantityInBatch,
    decimal UnitPrice,
    decimal TotalValue,
    Guid SampleAssetId);

public sealed record PagedAssetsResponse<T>(
    List<T> Items,
    int TotalCount,
    int Page,
    int PageSize,
    int TotalPages,
    List<string> AvailableReceiptVouchers,
    List<int> AvailablePurchaseYears);

public sealed record CreateAssetBatchRequest(
    string BatchCode,
    string Name,
    Guid ModelId,
    int Quantity,
    string? ReceiptVoucherNo,
    int? PurchaseYear,
    FundingSource FundingSource,
    UsagePurpose UsagePurpose,
    Guid? WarehouseLocationId,
    decimal UnitPrice,
    decimal? DepreciationRate,
    bool IsStateSecret,
    bool IsPhysicalInventoryOnly,
    bool IsPendingAccountingValuation,
    string? CustomSpecsJson);

public sealed record CreateAssetBatchResult(
    string BatchCode,
    int CreatedCount,
    string FirstAssetCode,
    string LastAssetCode,
    List<AssetDto> Assets);

public sealed record AssetQueryFilter(
    string? Search = null,
    string? BatchCode = null,
    string? ReceiptVoucherNo = null,
    int? PurchaseYear = null,
    Guid? UnitId = null,
    Guid? LocationId = null,
    Guid? CategoryId = null,
    AssetClass? AssetClass = null,
    AssetStatus? Status = null,
    FundingSource? FundingSource = null,
    string? SortBy = "name",
    string? SortDir = "asc",
    int Page = 1,
    int PageSize = 30,
    bool OnlyMyCustody = false);

public sealed record AssetDetailDto(
    AssetDto Asset,
    List<AssetDocumentDto> Documents,
    List<AssetRevaluationDto> Revaluations);

public sealed record CreateAssetRequest(
    string AssetCode,
    string Name,
    Guid ModelId,
    FundingSource FundingSource,
    UsagePurpose UsagePurpose,
    Guid? WarehouseLocationId,
    decimal OriginalCost,
    decimal? DepreciationRate,
    string? InsurancePolicyNo,
    DateOnly? InsuranceExpiry,
    bool IsStateSecret,
    bool IsPhysicalInventoryOnly,
    bool IsPendingAccountingValuation,
    Guid? ReplacesAssetId,
    string? CustomSpecsJson);

public sealed record UpdateAssetRequest(
    string Name,
    UsagePurpose UsagePurpose,
    string? InsurancePolicyNo,
    DateOnly? InsuranceExpiry,
    bool IsStateSecret,
    decimal? OriginalCostAttempt, // Nếu cố tình sửa trực tiếp -> BR-15 chặn 422!
    string? CustomSpecsJson,
    Guid? OperatorUserId = null);

public sealed record BulkImportAssetsResult(
    int TotalRows,
    int CreatedCount,
    int PendingValuationCount,
    int FailedCount,
    List<BulkImportErrorItem> Errors);
