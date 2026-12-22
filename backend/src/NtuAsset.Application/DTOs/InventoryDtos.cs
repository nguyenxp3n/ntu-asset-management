using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

public sealed record ConsumableBatchDto(
    Guid Id,
    string BatchCode,
    string Name,
    Guid CategoryId,
    string CategoryName,
    Guid UnitId,
    string UnitName,
    bool IsConsumedOnUse,
    int QuantityOnHand,
    string MeasureUnit,
    DateOnly? ExpiryDate,
    bool IsExpired,
    decimal UnitPrice);

public sealed record CreateConsumableRequest(
    string BatchCode,
    string Name,
    Guid CategoryId,
    Guid UnitId,
    bool IsConsumedOnUse,
    int InitialQuantity,
    string MeasureUnit,
    DateOnly? ExpiryDate,
    decimal UnitPrice);

public sealed record UseConsumableRequest(int Quantity, string Reason);

public sealed record DisposeExpiredConsumableRequest(int Quantity, string Reason, Guid FinanceConfirmerId);

public sealed record UpdateConsumableRequest(
    string Name,
    Guid CategoryId,
    Guid UnitId,
    bool IsConsumedOnUse,
    string MeasureUnit,
    DateOnly? ExpiryDate,
    decimal UnitPrice);

public sealed record ConsumableTransactionDto(
    Guid Id,
    ConsumableTxType TxType,
    int QuantityDelta,
    string ActorName,
    string Reason,
    DateTimeOffset CreatedAt);

public sealed record ConsumableBatchDetailDto(
    ConsumableBatchDto Batch,
    List<ConsumableTransactionDto> Transactions);

public sealed record SoftwareLicenseDto(
    Guid Id,
    string Code,
    string Name,
    string Vendor,
    string? LicenseKeyMasked,
    int TotalSeats,
    int AssignedSeats,
    DateOnly? ExpiryDate,
    decimal OriginalCost,
    Guid ManagingUnitId,
    string ManagingUnitName);

public sealed record CreateLicenseRequest(
    string Code,
    string Name,
    string Vendor,
    string? LicenseKeyMasked,
    int TotalSeats,
    DateOnly? ExpiryDate,
    decimal OriginalCost,
    Guid ManagingUnitId);

public sealed record UpdateLicenseRequest(
    string Name,
    string Vendor,
    string? LicenseKeyMasked,
    int TotalSeats,
    DateOnly? ExpiryDate,
    decimal OriginalCost,
    Guid ManagingUnitId);

public sealed record LicenseAssignmentDto(
    Guid Id,
    Guid? AssetId,
    string? AssetCode,
    string? AssetName,
    Guid? UserId,
    string? UserName,
    DateTimeOffset AssignedAt);

public sealed record SoftwareLicenseDetailDto(
    SoftwareLicenseDto License,
    List<LicenseAssignmentDto> Assignments);

public sealed record AssignLicenseRequest(Guid? AssetId, Guid? UserId);
