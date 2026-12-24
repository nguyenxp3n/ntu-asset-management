using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

// === Maintenance (WF-03 - 01/BTBDSC) ===
public sealed record CreateMaintenanceRequest(
    Guid AssetId,
    MaintenanceType MaintenanceType,
    string IssueDescription);

public sealed record UpdateMaintenanceRequest(
    MaintenanceType MaintenanceType,
    string IssueDescription);

public sealed record AcceptMaintenanceRequest(Guid? AssignedTechnicianId = null);

public sealed record AssignMaintenanceTechnicianRequest(Guid AssignedTechnicianId);

public sealed record SubmitTechnicianMaintenanceRequest(
    string TechnicianReportNote,
    bool IsRecoveryInitiative,
    bool SuggestsUnrepairable);

public sealed record CompleteMaintenanceRequest(
    decimal ActualCost,
    string ResolutionNote,
    bool IsRecoveryInitiative,
    bool IsUnrepairable);

public sealed record MaintenanceTicketDto(
    Guid Id,
    string FormCode,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    string ManagingUnitName,
    MaintenanceType MaintenanceType,
    string IssueDescription,
    string? ResolutionNote,
    decimal ActualCost,
    bool IsRecoveryInitiative,
    bool IsUnrepairable,
    WorkflowStatus Status,
    string ReportedByName,
    bool IneffectiveRepairAlert,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    Guid? AssignedTechnicianId = null,
    string? AssignedTechnicianName = null,
    string? TechnicianReportNote = null,
    bool TechnicianSuggestsUnrepairable = false,
    DateTimeOffset? TechnicianSubmittedAt = null);

// === Incident QR Cross-Unit (WF-07 - BR-19, BR-20) ===
public sealed record CreateIncidentRequest(
    Guid AssetId,
    IncidentSeverity Severity,
    string Description,
    string? PhotoUrl);

public sealed record UpdateIncidentRequest(
    IncidentSeverity Severity,
    string Description,
    string? PhotoUrl);

public sealed record ResolveIncidentRequest(
    bool IsForceMajeure,
    CompensationType CompensationType,
    decimal? CompensationAmount,
    string ResolutionNote,
    string? ReplacementAssetCode,
    string? ReplacementAssetName);

public sealed record IncidentReportDto(
    Guid Id,
    string ReportNo,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    string AssetUnitName,
    string ReporterName,
    bool IsCrossUnitReport,
    IncidentSeverity Severity,
    string Description,
    string? PhotoUrl,
    bool IsForceMajeure,
    CompensationType? CompensationType,
    decimal? CompensationAmount,
    Guid? ReplacementAssetId,
    string? ResolutionNote,
    WorkflowStatus Status,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ResolvedAt);

// === QR Inventory Audit (WF-08 - BR-13) ===
public sealed record CreateAuditSessionRequest(
    string Title,
    AuditSessionType SessionType,
    DateTimeOffset CutoffTimestamp,
    Guid? ScopeUnitId);

public sealed record UpdateAuditSessionRequest(
    string Title,
    AuditSessionType SessionType,
    DateTimeOffset CutoffTimestamp);

public sealed record ScanAuditQrRequest(
    string QrCode,
    Guid? ActualLocationId,
    AuditResult? ConditionOverride,
    string? Note);

public sealed record BulkUpdateAuditItemsRequest(
    List<Guid> ItemIds,
    AuditResult Result,
    string? Note);

public sealed record BulkUpdateAuditItemsResult(
    int UpdatedCount,
    AuditSessionDetailDto Detail);

public sealed record AuditItemDto(
    Guid Id,
    Guid? AssetId,
    string AssetCode,
    string AssetName,
    string? ExpectedLocationName,
    string? ActualLocationName,
    AuditResult Result,
    AdjustmentStatus AdjustmentStatus,
    DateTimeOffset? ScannedAt,
    string? Note);

public sealed record AuditSessionSummaryDto(
    Guid Id,
    string SessionCode,
    string Title,
    AuditSessionType SessionType,
    DateTimeOffset CutoffTimestamp,
    string ScopeUnitName,
    AuditSessionStatus Status,
    int TotalItems,
    int MatchedCount,
    int WrongLocationCount,
    int BrokenCount,
    int MissingCount,
    int SurplusCount,
    int PendingCount);

public sealed record AuditSessionDetailDto(
    AuditSessionSummaryDto Summary,
    List<AuditItemDto> Items);

public sealed record ScanAuditResponse(
    AuditItemDto Item,
    int MatchedCount,
    int TotalItems,
    string Message);

// === Usage Logs & Gate Pass (WF-09) ===
public sealed record CreateUsageLogRequest(Guid AssetId, DateOnly UsageDate, decimal HoursUsed, int SessionCount, string? Note);
public sealed record UpdateUsageLogRequest(DateOnly UsageDate, decimal HoursUsed, int SessionCount, string? Note);

public sealed record AssetUsageLogDto(
    Guid Id, Guid AssetId, string AssetCode, string AssetName,
    string LoggedByName, DateOnly UsageDate, decimal HoursUsed, int SessionCount, string? Note);

public sealed record CreateGatePassRequest(string QrCode, Guid CarrierUserId, string Purpose);
public sealed record UpdateGatePassRequest(Guid CarrierUserId, string Purpose);

public sealed record GatePassLogDto(
    Guid Id, Guid AssetId, string AssetCode, string AssetName,
    string CarrierName, string SecurityName, string Purpose,
    DateTimeOffset CheckedOutAt, DateTimeOffset? ReturnedAt);

// === Exploitation Contracts (BR-05, BR-10, BR-12, BR-18) ===
public sealed record CreateExploitationContractRequest(
    string ProposalNo,
    string ContractNo,
    Guid AssetId,
    Guid? ParentProposalId,
    string PartnerName,
    LeaseMethod LeaseMethod,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal ContractValue,
    decimal CostDepreciation,
    decimal CostValuationAuction,
    decimal CostManagement,
    decimal CostOther,
    bool HasThreeRequiredDocs);

public sealed record ExtendContractRequest(DateOnly NewEndDate, decimal NewContractValue);
public sealed record CloseContractRequest(decimal LesseeAddedInvestmentValue);

public sealed record UpdateExploitationContractRequest(
    string PartnerName,
    LeaseMethod LeaseMethod,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal ContractValue,
    decimal CostDepreciation,
    decimal CostValuationAuction,
    decimal CostManagement,
    decimal CostOther);

public sealed record ExploitationContractDto(
    Guid Id,
    string ProposalNo,
    string ContractNo,
    Guid AssetId,
    string AssetCode,
    string AssetName,
    string PartnerName,
    LeaseMethod LeaseMethod,
    DateOnly StartDate,
    DateOnly EndDate,
    decimal ContractValue,
    decimal LesseeAddedInvestmentValue,
    decimal TotalOperatingCosts,
    decimal NetRevenue,
    bool HasThreeRequiredDocs,
    WorkflowStatus Status,
    decimal CostDepreciation = 0m,
    decimal CostValuationAuction = 0m,
    decimal CostManagement = 0m,
    decimal CostOther = 0m);

// === Public Disclosure 01-04/CKTS (BR-11, BR-21) ===
public sealed record PublicDisclosureUnitDto(Guid Id, string Code, string Name);

public sealed record PublicDisclosureResponse(
    string FormCode,
    string FormTitle,
    int Year,
    string ScopeTitle,
    int TotalRecords,
    decimal TotalValue,
    List<Dictionary<string, object?>> Rows);

public sealed record RegulationDocumentDto(
    Guid Id, string DocNumber, string Title, string Category, DateOnly IssuedDate, string Summary, string? FileUrl);

public sealed record CreateRegulationRequest(
    string DocNumber, string Title, string Category, DateOnly IssuedDate, string Summary, string? FileUrl);

public sealed record UpdateRegulationRequest(
    string DocNumber, string Title, string Category, DateOnly IssuedDate, string Summary, string? FileUrl);

public sealed record CreateFeedbackRequest(string Subject, string Content);
public sealed record UpdateFeedbackRequest(string Subject, string Content);
public sealed record RespondFeedbackRequest(string ResponseNote);

public sealed record FeedbackSuggestionDto(
    Guid Id, string SubmittedByName, string SubmittedByCode, string Subject, string Content,
    string Status, string? ResponseNote, DateTimeOffset CreatedAt, DateTimeOffset? RespondedAt);
