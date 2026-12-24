using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

public sealed record AllocateAssetRequest(
    Guid ManagingUnitId,
    Guid HomeLocationId,
    Guid? AssignedUserId,
    DateOnly? PutInUseDate,
    string? DocumentRefNo,
    string? QuotaExceptionReason,
    Guid? OperatorUserId = null);

public sealed record AllocateAssetResult(
    AssetDto Asset,
    bool ExceedsQuotaWarning,
    string? QuotaWarningMessage);

public sealed record ReclaimAssetRequest(string Reason, string? DecisionRefNo);

public sealed record CreateTransferRequest(
    Guid AssetId,
    TransferScope Scope,
    Guid ToUnitId,
    Guid? ToLocationId,
    Guid? ToAssignedUserId,
    string Reason,
    decimal PaymentAmount = 0m);

public sealed record UpdateTransferRequest(
    Guid ToUnitId,
    Guid? ToLocationId,
    Guid? ToAssignedUserId,
    string Reason);

public sealed record TransferMinuteItemDto(
    Guid Id,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    string? FromLocationName,
    string? ToLocationName,
    string? ToAssignedUserName);

public sealed record UnitAssetManagerDto(
    Guid UserId,
    string EmployeeCode,
    string FullName,
    string Email,
    string UnitName,
    string RoleCode);

public sealed record AssignableUserDto(
    Guid UserId,
    string EmployeeCode,
    string FullName,
    Guid UnitId,
    string UnitName);

public sealed record CreateBulkTransferMinuteRequest(
    string? RequestNo,
    DateOnly? MinuteDate,
    Guid ToUnitId,
    Guid? ToLocationId,
    Guid? ToAssignedUserId,
    bool IsUserAssignment,
    string Reason,
    List<Guid> AssetIds);

public sealed record AddTransferMinuteItemsRequest(
    List<Guid> AssetIds,
    Guid? ToLocationId,
    Guid? ToAssignedUserId);

public sealed record TransferRequestDto(
    Guid Id,
    string RequestNo,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    TransferScope Scope,
    Guid FromUnitId,
    string FromUnitName,
    Guid ToUnitId,
    string ToUnitName,
    Guid? FromLocationId,
    string? FromLocationName,
    Guid? ToLocationId,
    string? ToLocationName,
    string Reason,
    decimal PaymentAmount,
    WorkflowStatus Status,
    string RequestedByName,
    Guid? ApprovedById,
    Guid? ActedAsDelegateForId,
    Guid? ConfirmedByHtId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    DateOnly? MinuteDate = null,
    bool IsUserAssignment = false,
    bool IsLocked = false,
    string? SignedMinuteFileName = null,
    int ItemCount = 1,
    List<TransferMinuteItemDto>? Items = null,
    Guid? ToAssignedUserId = null);

public sealed record CreateDisposalRequest(
    Guid AssetId,
    DisposalMethod Method,
    DestroyTechnique DestroyTechnique,
    string Reason);

public sealed record UpdateDisposalRequest(
    DisposalMethod Method,
    DestroyTechnique DestroyTechnique,
    string Reason);

public sealed record ApproveDisposalRequest(string? DecisionRefNo);

public sealed record CompleteDisposalRequest(
    decimal ProceedsAmount,
    decimal ExpenseAmount,
    bool CreateSalvagedAsset,
    string? SalvagedAssetCode,
    string? SalvagedAssetName,
    decimal? SalvagedEstimatedValue);

public sealed record DisposalRequestDto(
    Guid Id,
    string RequestNo,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    decimal AssetOriginalCost,
    DisposalMethod Method,
    DestroyTechnique DestroyTechnique,
    string Reason,
    bool RequiresMoetApproval,
    decimal ProceedsAmount,
    decimal ExpenseAmount,
    decimal NetSupplementAmount,
    string? DecisionRefNo,
    WorkflowStatus Status,
    string RequestedByName,
    Guid? SalvagedAssetId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt);

public sealed record RestructureUnitRequest(
    Guid SourceUnitId,
    Guid TargetUnitId,
    string DecisionRefNo,
    string Reason,
    bool DeactivateSourceUnit = false);

public sealed record RestructureUnitResult(
    int TransferredAssetCount,
    string SourceUnitName,
    string TargetUnitName,
    string DecisionRefNo);

public sealed record ProcurementLineItem(
    Guid CategoryId,
    string ItemName,
    int Quantity,
    decimal EstimatedUnitPrice);

public sealed record CreateProcurementPlanRequest(
    int FiscalYear,
    Guid UnitId,
    BudgetSource BudgetSource,
    string Title,
    string? QuotaJustification,
    List<ProcurementLineItem> LineItems);

public sealed record UpdateProcurementPlanRequest(
    int FiscalYear,
    BudgetSource BudgetSource,
    string Title,
    string? QuotaJustification,
    List<ProcurementLineItem> LineItems);

public sealed record ProcurementPlanDto(
    Guid Id,
    string PlanCode,
    int FiscalYear,
    Guid UnitId,
    string UnitName,
    BudgetSource BudgetSource,
    string Title,
    decimal TotalEstimatedCost,
    bool ExceedsQuotaWarning,
    string? QuotaJustification,
    WorkflowStatus Status,
    string LineItemsJson,
    string CreatedByName,
    DateTimeOffset CreatedAt);
