using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

public sealed record BreakdownItemDto(
    string Key,
    string Label,
    int Count,
    decimal OriginalCost,
    decimal RemainingValue);

public sealed record QuarterlyVariationDto(
    int Quarter,
    string QuarterLabel,
    int NewAssetsCount,
    decimal NewAssetsValue,
    int TransfersCompletedCount,
    int DisposalsCompletedCount,
    decimal DisposalProceeds,
    int MaintenanceCount,
    decimal MaintenanceCost,
    int ContractsCount,
    decimal ExploitationNetRevenue);

public sealed record DashboardOverviewDto(
    int Year,
    int? SelectedQuarter,
    int TotalAssets,
    int InUseAssets,
    int InStockAssets,
    int UnderMaintenanceAssets,
    int LeasedAssets,
    int DisposedOrWrittenOffAssets,
    int PendingValuationAssets,
    int StateSecretAssets,
    int TotalUnits,
    int IndependentUnits,
    int TotalLocations,
    int TotalUsers,
    decimal TotalOriginalCost,
    decimal TotalAccumulatedDepreciation,
    decimal TotalRemainingValue,
    decimal TotalMaintenanceCost,
    decimal TotalExploitationNetRevenue,
    List<BreakdownItemDto> ByUnit,
    List<BreakdownItemDto> ByStatus,
    List<BreakdownItemDto> ByAssetClass,
    List<BreakdownItemDto> ByFundingSource,
    List<QuarterlyVariationDto> QuarterlyVariations);

public sealed record SmartAlertItemDto(
    string AlertCode,      // ALERT-01 .. ALERT-04
    string Severity,       // HIGH, MEDIUM, LOW
    string Title,
    string Description,
    string RecommendedAction,
    string ActionRoute,
    string EntityCode,
    string EntityName,
    string? UnitName,
    DateOnly? DueDate);

public sealed record SmartAlertsResponse(
    int TotalAlerts,
    int Alert01IdleCount,
    int Alert02IneffectiveRepairCount,
    int Alert03MaintenanceDueCount,
    int Alert04ExpiringCount,
    List<SmartAlertItemDto> Alerts);

public sealed record RunDepreciationRequest(int Months, string PeriodLabel);

public sealed record RunDepreciationResult(
    string PeriodLabel,
    int Months,
    int ProcessedAssetsCount,
    int SkippedAssetsCount,
    decimal TotalDepreciatedAmount,
    DateTimeOffset ExecutedAt);
