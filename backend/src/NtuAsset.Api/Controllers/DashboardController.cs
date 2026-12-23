using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class DashboardController(DashboardService dashboard, IExportDocumentService exporter) : ControllerBase
{
    private bool CanSeeStateSecret()
    {
        var roles = User.GetRoles();
        return roles.Contains(NtuAsset.Domain.Enums.SystemRole.INFRA_IT_ADMIN)
               || roles.Contains(NtuAsset.Domain.Enums.SystemRole.RECTOR)
               || roles.Contains(NtuAsset.Domain.Enums.SystemRole.FINANCE_STAFF);
    }

    [HttpGet("dashboard/overview")]
    public async Task<ActionResult<DashboardOverviewDto>> GetOverview(
        [FromQuery] int year = 2026, [FromQuery] int? quarter = null, CancellationToken ct = default)
        => Ok(await dashboard.GetOverviewAsync(year, quarter, CanSeeStateSecret(), ct));

    [HttpGet("dashboard/alerts")]
    public async Task<ActionResult<SmartAlertsResponse>> GetAlerts(CancellationToken ct = default)
        => Ok(await dashboard.GetSmartAlertsAsync(CanSeeStateSecret(), ct));

    [HttpPost("depreciation/run")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<RunDepreciationResult>> RunDepreciation(
        [FromBody] RunDepreciationRequest req, CancellationToken ct = default)
        => Ok(await dashboard.RunPeriodicDepreciationAsync(User.GetUserId(), req, ct));

    [HttpGet("exports/excel/quarterly-report")]
    [Authorize(Policy = PolicyNames.AuditViewer)]
    public async Task<IActionResult> ExportQuarterlyExcel(
        [FromQuery] int year = 2026, [FromQuery] int? quarter = null, CancellationToken ct = default)
    {
        var overview = await dashboard.GetOverviewAsync(year, quarter, CanSeeStateSecret(), ct);
        var bytes = exporter.ExportQuarterlyReportExcel(overview);
        var suffix = quarter.HasValue ? $"Q{quarter.Value}_{year}" : $"{year}";
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"NTU_BaoCaoBienDong_{suffix}.xlsx");
    }

    [HttpGet("exports/pdf/party-report")]
    [Authorize(Policy = PolicyNames.AuditViewer)]
    public async Task<IActionResult> ExportPartyReportPdf(
        [FromQuery] int year = 2026, [FromQuery] int? quarter = null, CancellationToken ct = default)
    {
        var canSee = CanSeeStateSecret();
        var overview = await dashboard.GetOverviewAsync(year, quarter, canSee, ct);
        var alerts = await dashboard.GetSmartAlertsAsync(canSee, ct);
        var bytes = exporter.ExportPartyCommitteeReportPdf(overview, alerts);
        var suffix = quarter.HasValue ? $"Q{quarter.Value}_{year}" : $"{year}";
        return File(bytes, "application/pdf", $"NTU_BaoCaoGiaiTrinh_DangUy_{suffix}.pdf");
    }
}
