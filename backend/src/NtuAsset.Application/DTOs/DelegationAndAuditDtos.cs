namespace NtuAsset.Application.DTOs;

public sealed record CreateDelegationRequest(
    Guid DelegatorId,
    Guid DelegateId,
    string Scope,
    string? DecisionRefNo,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidTo);

public sealed record UpdateDelegationRequest(
    string Scope,
    string? DecisionRefNo,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidTo);

public sealed record DelegationDto(
    Guid Id,
    Guid DelegatorId,
    string DelegatorCode,
    string DelegatorName,
    Guid DelegateId,
    string DelegateCode,
    string DelegateName,
    string Scope,
    string? DecisionRefNo,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidTo,
    bool IsRevoked,
    bool IsCurrentlyActive);

public sealed record AuditLogDto(
    Guid Id,
    string EntityName,
    Guid EntityId,
    string Action,
    Guid ActorId,
    string ActorCode,
    string ActorName,
    Guid? ActedAsDelegateForId,
    string? DocumentRefNo,
    string? BeforeJson,
    string? AfterJson,
    DateTimeOffset OccurredAt);
