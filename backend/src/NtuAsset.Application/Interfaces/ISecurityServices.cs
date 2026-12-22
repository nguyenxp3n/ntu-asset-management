using NtuAsset.Application.DTOs;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Interfaces;

public interface IPasswordHasherService
{
    string HashPassword(User user, string plainPassword);
    bool VerifyPassword(User user, string plainPassword);
}

public interface IJwtTokenService
{
    string GenerateAccessToken(User user, IEnumerable<SystemRole> activeRoles, bool isPasswordChangeOnly = false);
    (string PlainToken, string TokenHash, DateTimeOffset ExpiresAt) GenerateRefreshToken();
    string HashToken(string plainToken);
}

public interface IAuditLogService
{
    void StageLog(
        string entityName,
        Guid entityId,
        string action,
        Guid actorId,
        object? before = null,
        object? after = null,
        Guid? actedAsDelegateForId = null,
        string? documentRefNo = null);
}

public interface IExcelUserImportService
{
    Task<List<ImportedUserRow>> ParseUsersExcelAsync(Stream stream, CancellationToken ct = default);
    byte[] GenerateImportTemplate();
}

public sealed record ImportedUserRow(
    int RowNumber,
    string EmployeeCode,
    string FullName,
    string Email,
    string UnitCode,
    string RoleCode,
    string? InitialPassword,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo);

public interface IExcelAssetImportService
{
    Task<List<ImportedAssetRow>> ParseAssetsExcelAsync(Stream stream, CancellationToken ct = default);
    byte[] GenerateAssetImportTemplate();
}

public sealed record ImportedAssetRow(
    int RowNumber,
    string AssetCode,
    string Name,
    string ModelCode,
    string UnitCode,
    string? LocationCode,
    string FundingSource,
    string UsagePurpose,
    decimal? OriginalCost,
    DateOnly? PutInUseDate,
    bool IsStateSecret,
    string? CustomSpecsJson);

public interface IExportDocumentService
{
    byte[] ExportPublicDisclosureExcel(string formCode, int year, string scopeTitle, List<Dictionary<string, object?>> rows);
    byte[] ExportPublicDisclosurePdf(string formCode, int year, string scopeTitle, List<Dictionary<string, object?>> rows);
    byte[] ExportMaintenanceForm01Pdf(
        string formCode, string assetCode, string assetName, string unitName,
        string reporterName, string issueDescription, decimal actualCost, string status, DateTimeOffset createdAt);
    byte[] ExportAuditSessionPdf(
        string sessionCode, string title, DateTimeOffset cutoff,
        int total, int matched, int wrongLoc, int broken, int missing, int surplus,
        List<(string Code, string Name, string ExpectedLoc, string Result, string Note)> items);
    byte[] ExportAuditSessionExcel(
        string sessionCode, string title, string scopeUnitName, DateTimeOffset cutoff,
        int total, int matched, int wrongLoc, int broken, int missing, int surplus, int pending,
        List<(string Code, string Name, string ExpectedLoc, string ActualLoc, string Result, string AdjustmentStatus, string Note)> items);
    byte[] ExportQuarterlyReportExcel(DashboardOverviewDto overview);
    byte[] ExportPartyCommitteeReportPdf(DashboardOverviewDto overview, SmartAlertsResponse alerts);
    byte[] ExportAssetSummaryExcel(string scopeTitle, List<AssetBatchSummaryDto> batches);
    byte[] ExportAssetListExcel(string scopeTitle, List<AssetDto> assets);
}
