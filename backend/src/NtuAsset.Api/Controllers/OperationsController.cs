using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Application.Services;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class OperationsController(OperationsService ops, IExportDocumentService exporter) : ControllerBase
{
    private bool IsInfraAdmin() => User.GetRoles().Contains(SystemRole.INFRA_IT_ADMIN);

    private bool CanSeeStateSecret()
    {
        var roles = User.GetRoles();
        return roles.Contains(SystemRole.INFRA_IT_ADMIN)
            || roles.Contains(SystemRole.RECTOR)
            || roles.Contains(SystemRole.FINANCE_STAFF);
    }

    private bool CanReadAllOperations()
        => CanSeeStateSecret() || User.GetRoles().Contains(SystemRole.AUDITOR);

    private bool CanReadAllAuditSessions()
        => CanReadAllOperations() || User.GetRoles().Contains(SystemRole.LAB_COORD);

    private bool CanReadAllGatePasses()
        => CanReadAllOperations() || User.GetRoles().Contains(SystemRole.GATE_SECURITY);

    private Guid? GetOpsRestrictUnitId() => CanReadAllOperations() ? null : User.GetUnitId();
    private Guid? GetAuditRestrictUnitId() => CanReadAllAuditSessions() ? null : User.GetUnitId();
    private Guid? GetWriteRestrictUnitId() => CanSeeStateSecret() ? null : User.GetUnitId();

    // === WF-03: Bảo trì / Sửa chữa (01/BTBDSC) ===
    [HttpGet("maintenance-tickets")]
    public async Task<ActionResult<List<MaintenanceTicketDto>>> ListMaintenance(CancellationToken ct)
        => Ok(await ops.ListMaintenanceAsync(User.GetUserId(), GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpGet("maintenance-tickets/{id:guid}")]
    public async Task<ActionResult<MaintenanceTicketDto>> GetMaintenance(Guid id, CancellationToken ct)
        => Ok(await ops.GetMaintenanceDetailAsync(id, User.GetUserId(), GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpPost("maintenance-tickets")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<ActionResult<MaintenanceTicketDto>> CreateMaintenance([FromBody] CreateMaintenanceRequest req, CancellationToken ct)
        => Created("", await ops.CreateMaintenanceAsync(User.GetUserId(), GetWriteRestrictUnitId(), CanSeeStateSecret(), req, ct));

    [HttpPut("maintenance-tickets/{id:guid}")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<ActionResult<MaintenanceTicketDto>> UpdateMaintenance(Guid id, [FromBody] UpdateMaintenanceRequest req, CancellationToken ct)
        => Ok(await ops.UpdateMaintenanceAsync(User.GetUserId(), IsInfraAdmin(), id, req, ct));

    [HttpDelete("maintenance-tickets/{id:guid}")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<IActionResult> DeleteMaintenance(Guid id, CancellationToken ct)
    {
        await ops.DeleteMaintenanceAsync(User.GetUserId(), IsInfraAdmin(), id, ct);
        return NoContent();
    }

    [HttpGet("maintenance-tickets/technicians")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<List<AssignableUserDto>>> ListMaintenanceTechnicians(CancellationToken ct)
        => Ok(await ops.ListMaintenanceTechniciansAsync(ct));

    [HttpPost("maintenance-tickets/{id:guid}/accept")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<MaintenanceTicketDto>> AcceptMaintenance(
        Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AcceptMaintenanceRequest? req, CancellationToken ct)
        => Ok(await ops.AcceptMaintenanceAsync(User.GetUserId(), id, req?.AssignedTechnicianId, ct));

    [HttpPost("maintenance-tickets/{id:guid}/assign")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<MaintenanceTicketDto>> AssignMaintenanceTechnician(
        Guid id, [FromBody] AssignMaintenanceTechnicianRequest req, CancellationToken ct)
        => Ok(await ops.AssignMaintenanceTechnicianAsync(User.GetUserId(), id, req.AssignedTechnicianId, ct));

    [HttpPost("maintenance-tickets/{id:guid}/technician-submit")]
    [Authorize(Policy = PolicyNames.MaintenanceExecutor)]
    public async Task<ActionResult<MaintenanceTicketDto>> SubmitTechnicianMaintenance(
        Guid id, [FromBody] SubmitTechnicianMaintenanceRequest req, CancellationToken ct)
        => Ok(await ops.SubmitTechnicianReportAsync(User.GetUserId(), IsInfraAdmin(), CanSeeStateSecret(), id, req, ct));

    [HttpPost("maintenance-tickets/{id:guid}/complete")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<MaintenanceTicketDto>> CompleteMaintenance(Guid id, [FromBody] CompleteMaintenanceRequest req, CancellationToken ct)
        => Ok(await ops.CompleteMaintenanceAsync(User.GetUserId(), id, req, ct));

    [HttpGet("maintenance-tickets/{id:guid}/pdf")]
    public async Task<IActionResult> ExportMaintenancePdf(Guid id, CancellationToken ct)
    {
        var t = await ops.GetMaintenanceDetailAsync(id, User.GetUserId(), GetOpsRestrictUnitId(), CanSeeStateSecret(), ct);
        var pdf = exporter.ExportMaintenanceForm01Pdf(
            t.FormCode, t.AssetCode, t.AssetName, t.ManagingUnitName,
            t.ReportedByName, t.IssueDescription, t.ActualCost, t.Status.ToString(), t.CreatedAt);
        return File(pdf, "application/pdf", $"{t.FormCode.Replace("/", "_")}.pdf");
    }

    // === WF-07: Báo sự cố QR xuyên đơn vị (BR-19, BR-20) ===
    [HttpGet("incidents")]
    public async Task<ActionResult<List<IncidentReportDto>>> ListIncidents(CancellationToken ct)
        => Ok(await ops.ListIncidentsAsync(User.GetUserId(), GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpGet("incidents/{id:guid}")]
    public async Task<ActionResult<IncidentReportDto>> GetIncident(Guid id, CancellationToken ct)
        => Ok(await ops.GetIncidentDetailAsync(id, User.GetUserId(), GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpPost("incidents")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<ActionResult<IncidentReportDto>> ReportIncident([FromBody] CreateIncidentRequest req, CancellationToken ct)
        => Created("", await ops.ReportIncidentAsync(User.GetUserId(), User.GetUnitId(), req, CanSeeStateSecret(), ct));

    [HttpPut("incidents/{id:guid}")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<ActionResult<IncidentReportDto>> UpdateIncident(Guid id, [FromBody] UpdateIncidentRequest req, CancellationToken ct)
        => Ok(await ops.UpdateIncidentAsync(User.GetUserId(), IsInfraAdmin(), id, req, ct));

    [HttpDelete("incidents/{id:guid}")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<IActionResult> DeleteIncident(Guid id, CancellationToken ct)
    {
        await ops.DeleteIncidentAsync(User.GetUserId(), IsInfraAdmin(), id, ct);
        return NoContent();
    }

    [HttpPost("incidents/{id:guid}/resolve")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<IncidentReportDto>> ResolveIncident(Guid id, [FromBody] ResolveIncidentRequest req, CancellationToken ct)
        => Ok(await ops.ResolveIncidentAsync(User.GetUserId(), id, req, ct));

    // === WF-08: Kiểm kê QR mốc 0h00 ngày 01/01 (BR-13) ===
    [HttpGet("audit-sessions")]
    public async Task<ActionResult<List<AuditSessionSummaryDto>>> ListAuditSessions(CancellationToken ct)
        => Ok(await ops.ListAuditSessionsAsync(GetAuditRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpGet("audit-sessions/{id:guid}")]
    public async Task<ActionResult<AuditSessionDetailDto>> GetAuditSession(Guid id, CancellationToken ct)
        => Ok(await ops.GetAuditSessionDetailAsync(id, GetAuditRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpPost("audit-sessions")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AuditSessionDetailDto>> CreateAuditSession([FromBody] CreateAuditSessionRequest req, CancellationToken ct)
        => Created("", await ops.CreateAuditSessionAsync(User.GetUserId(), req, ct));

    [HttpPut("audit-sessions/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AuditSessionDetailDto>> UpdateAuditSession(Guid id, [FromBody] UpdateAuditSessionRequest req, CancellationToken ct)
        => Ok(await ops.UpdateAuditSessionAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("audit-sessions/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteAuditSession(Guid id, CancellationToken ct)
    {
        await ops.DeleteAuditSessionAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("audit-sessions/{id:guid}/scan")]
    [Authorize(Policy = PolicyNames.AuditOperator)]
    public async Task<ActionResult<ScanAuditResponse>> ScanAuditQr(Guid id, [FromBody] ScanAuditQrRequest req, CancellationToken ct)
        => Ok(await ops.ScanAuditQrAsync(User.GetUserId(), GetWriteRestrictUnitId(), CanSeeStateSecret(), id, req, ct));

    [HttpPost("audit-sessions/{id:guid}/bulk-update")]
    [Authorize(Policy = PolicyNames.AuditOperator)]
    public async Task<ActionResult<BulkUpdateAuditItemsResult>> BulkUpdateAudit(Guid id, [FromBody] BulkUpdateAuditItemsRequest req, CancellationToken ct)
        => Ok(await ops.BulkUpdateAuditItemsAsync(User.GetUserId(), GetWriteRestrictUnitId(), CanSeeStateSecret(), id, req, ct));

    [HttpPost("audit-sessions/{id:guid}/reconcile")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<AuditSessionDetailDto>> ReconcileAudit(Guid id, CancellationToken ct)
        => Ok(await ops.FinalizeScanAndReconcileAsync(User.GetUserId(), id, ct));

    [HttpPost("audit-sessions/{id:guid}/close")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<AuditSessionDetailDto>> CloseAuditSession(Guid id, CancellationToken ct)
        => Ok(await ops.CloseAuditSessionAsync(User.GetUserId(), id, ct));

    [HttpPost("audit-sessions/{id:guid}/items/{itemId:guid}/approve")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<AuditItemDto>> ApproveAuditAdjustment(Guid id, Guid itemId, CancellationToken ct)
        => Ok(await ops.ApproveAuditAdjustmentAsync(User.GetUserId(), id, itemId, ct));

    [HttpGet("audit-sessions/{id:guid}/pdf")]
    public async Task<IActionResult> ExportAuditPdf(Guid id, CancellationToken ct)
    {
        var detail = await ops.GetAuditSessionDetailAsync(id, GetAuditRestrictUnitId(), CanSeeStateSecret(), ct);
        var s = detail.Summary;
        var rows = detail.Items.Select(i => (
            i.AssetCode, i.AssetName, i.ExpectedLocationName ?? "—", i.Result.ToString(), i.Note ?? "")).ToList();
        var pdf = exporter.ExportAuditSessionPdf(
            s.SessionCode, s.Title, s.CutoffTimestamp,
            s.TotalItems, s.MatchedCount, s.WrongLocationCount, s.BrokenCount, s.MissingCount, s.SurplusCount, rows);
        return File(pdf, "application/pdf", $"BienBanKiemKe_{s.SessionCode}.pdf");
    }

    [HttpGet("audit-sessions/{id:guid}/excel")]
    public async Task<IActionResult> ExportAuditExcel(Guid id, CancellationToken ct)
    {
        var detail = await ops.GetAuditSessionDetailAsync(id, GetAuditRestrictUnitId(), CanSeeStateSecret(), ct);
        var s = detail.Summary;
        var rows = detail.Items.Select(i => (
            i.AssetCode,
            i.AssetName,
            i.ExpectedLocationName ?? "—",
            i.ActualLocationName ?? "—",
            i.Result.ToString(),
            i.AdjustmentStatus.ToString(),
            i.Note ?? "")).ToList();
        var xlsx = exporter.ExportAuditSessionExcel(
            s.SessionCode, s.Title, s.ScopeUnitName, s.CutoffTimestamp,
            s.TotalItems, s.MatchedCount, s.WrongLocationCount, s.BrokenCount,
            s.MissingCount, s.SurplusCount, s.PendingCount, rows);
        return File(xlsx,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"BaoCaoKiemKe_KHTC_{s.SessionCode}.xlsx");
    }

    // === WF-09: Nhật ký sử dụng & Kiểm soát cổng ===
    [HttpGet("usage-logs")]
    public async Task<ActionResult<List<AssetUsageLogDto>>> ListUsageLogs([FromQuery] Guid? assetId, CancellationToken ct)
        => Ok(await ops.ListUsageLogsAsync(assetId, GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpGet("usage-logs/{id:guid}")]
    public async Task<ActionResult<AssetUsageLogDto>> GetUsageLog(Guid id, CancellationToken ct)
        => Ok(await ops.GetUsageLogDetailAsync(id, GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpPost("usage-logs")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<ActionResult<AssetUsageLogDto>> CreateUsageLog([FromBody] CreateUsageLogRequest req, CancellationToken ct)
        => Created("", await ops.CreateUsageLogAsync(User.GetUserId(), GetWriteRestrictUnitId(), CanSeeStateSecret(), req, ct));

    [HttpPut("usage-logs/{id:guid}")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<ActionResult<AssetUsageLogDto>> UpdateUsageLog(Guid id, [FromBody] UpdateUsageLogRequest req, CancellationToken ct)
        => Ok(await ops.UpdateUsageLogAsync(User.GetUserId(), IsInfraAdmin(), id, req, ct));

    [HttpDelete("usage-logs/{id:guid}")]
    [Authorize(Policy = PolicyNames.OperationalStaff)]
    public async Task<IActionResult> DeleteUsageLog(Guid id, CancellationToken ct)
    {
        await ops.DeleteUsageLogAsync(User.GetUserId(), IsInfraAdmin(), id, ct);
        return NoContent();
    }

    [HttpGet("gate-passes/carrier-users")]
    [Authorize(Policy = PolicyNames.GateSecurityOrAdmin)]
    public async Task<ActionResult<List<AssignableUserDto>>> ListGatePassCarrierUsers(CancellationToken ct)
        => Ok(await ops.ListCarrierUsersAsync(ct));

    [HttpGet("gate-passes")]
    public async Task<ActionResult<List<GatePassLogDto>>> ListGatePasses(CancellationToken ct)
        => Ok(await ops.ListGatePassesAsync(User.GetUserId(), CanReadAllGatePasses() ? null : User.GetUnitId(), CanSeeStateSecret(), ct));

    [HttpGet("gate-passes/{id:guid}")]
    public async Task<ActionResult<GatePassLogDto>> GetGatePass(Guid id, CancellationToken ct)
        => Ok(await ops.GetGatePassDetailAsync(id, User.GetUserId(), CanReadAllGatePasses() ? null : User.GetUnitId(), CanSeeStateSecret(), ct));

    [HttpPost("gate-passes/check-out")]
    [Authorize(Policy = PolicyNames.GateSecurityOrAdmin)]
    public async Task<ActionResult<GatePassLogDto>> CheckOutGate([FromBody] CreateGatePassRequest req, CancellationToken ct)
        => Created("", await ops.CheckOutGateAsync(User.GetUserId(), req, ct));

    [HttpPut("gate-passes/{id:guid}")]
    [Authorize(Policy = PolicyNames.GateSecurityOrAdmin)]
    public async Task<ActionResult<GatePassLogDto>> UpdateGatePass(Guid id, [FromBody] UpdateGatePassRequest req, CancellationToken ct)
        => Ok(await ops.UpdateGatePassAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("gate-passes/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteGatePass(Guid id, CancellationToken ct)
    {
        await ops.DeleteGatePassAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("gate-passes/{id:guid}/check-in")]
    [Authorize(Policy = PolicyNames.GateSecurityOrAdmin)]
    public async Task<ActionResult<GatePassLogDto>> CheckInGate(Guid id, CancellationToken ct)
        => Ok(await ops.CheckInGateAsync(User.GetUserId(), id, ct));

    // === Hợp đồng Cho thuê / Liên kết (BR-05, BR-10, BR-12, BR-18) ===
    [HttpGet("exploitation-contracts")]
    public async Task<ActionResult<List<ExploitationContractDto>>> ListContracts(CancellationToken ct)
        => Ok(await ops.ListContractsAsync(GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpGet("exploitation-contracts/{id:guid}")]
    public async Task<ActionResult<ExploitationContractDto>> GetContract(Guid id, CancellationToken ct)
        => Ok(await ops.GetContractDetailAsync(id, GetOpsRestrictUnitId(), CanSeeStateSecret(), ct));

    [HttpPost("exploitation-contracts")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<ExploitationContractDto>> CreateContract([FromBody] CreateExploitationContractRequest req, CancellationToken ct)
        => Created("", await ops.CreateContractAsync(User.GetUserId(), req, ct));

    [HttpPut("exploitation-contracts/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<ExploitationContractDto>> UpdateContract(Guid id, [FromBody] UpdateExploitationContractRequest req, CancellationToken ct)
        => Ok(await ops.UpdateContractAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("exploitation-contracts/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<IActionResult> DeleteContract(Guid id, CancellationToken ct)
    {
        await ops.DeleteContractAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("exploitation-contracts/{id:guid}/extend")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<ExploitationContractDto>> ExtendContract(Guid id, [FromBody] ExtendContractRequest req, CancellationToken ct)
        => Ok(await ops.ExtendContractAsync(User.GetUserId(), id, req, ct));

    [HttpPost("exploitation-contracts/{id:guid}/close")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<ExploitationContractDto>> CloseContract(Guid id, [FromBody] CloseContractRequest req, CancellationToken ct)
        => Ok(await ops.CloseContractAsync(User.GetUserId(), id, req, ct));
}
