using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api")]
public class PublicDisclosureController(
    PublicDisclosureService disclosure,
    IExportDocumentService exporter) : ControllerBase
{
    /// <summary>
    /// Điều 10 QĐ 686: Công khai tài sản công (01-CKTS -> 04-CKTS), lọc cứng tài sản bí mật nhà nước (BR-11).
    /// </summary>
    [HttpGet("public-disclosure/units")]
    [AllowAnonymous]
    public async Task<ActionResult<List<PublicDisclosureUnitDto>>> ListPublicUnits(CancellationToken ct)
        => Ok(await disclosure.ListPublicUnitsAsync(ct));

    [HttpGet("public-disclosure/{formCode}")]
    [AllowAnonymous]
    public async Task<ActionResult<PublicDisclosureResponse>> GetDisclosureForm(
        string formCode, [FromQuery] int year = 2026, [FromQuery] Guid? unitId = null, CancellationToken ct = default)
        => Ok(await disclosure.GetFormAsync(formCode, year, unitId, ct));

    [HttpGet("public-disclosure/{formCode}/export/excel")]
    [AllowAnonymous]
    [EnableRateLimiting("PublicExport")]
    public async Task<IActionResult> ExportExcel(
        string formCode, [FromQuery] int year = 2026, [FromQuery] Guid? unitId = null, CancellationToken ct = default)
    {
        var data = await disclosure.GetFormAsync(formCode, year, unitId, ct);
        var bytes = exporter.ExportPublicDisclosureExcel(data.FormCode, data.Year, data.ScopeTitle, data.Rows);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"NTU_{data.FormCode.Replace("/", "_")}_{year}.xlsx");
    }

    [HttpGet("public-disclosure/{formCode}/export/pdf")]
    [AllowAnonymous]
    [EnableRateLimiting("PublicExport")]
    public async Task<IActionResult> ExportPdf(
        string formCode, [FromQuery] int year = 2026, [FromQuery] Guid? unitId = null, CancellationToken ct = default)
    {
        var data = await disclosure.GetFormAsync(formCode, year, unitId, ct);
        var bytes = exporter.ExportPublicDisclosurePdf(data.FormCode, data.Year, data.ScopeTitle, data.Rows);
        return File(bytes, "application/pdf", $"NTU_{data.FormCode.Replace("/", "_")}_{year}.pdf");
    }

    [HttpGet("regulations")]
    [AllowAnonymous]
    public async Task<ActionResult<List<RegulationDocumentDto>>> ListRegulations(CancellationToken ct)
        => Ok(await disclosure.ListRegulationsAsync(ct));

    [HttpGet("regulations/{id:guid}")]
    [AllowAnonymous]
    public async Task<ActionResult<RegulationDocumentDto>> GetRegulation(Guid id, CancellationToken ct)
        => Ok(await disclosure.GetRegulationDetailAsync(id, ct));

    [HttpPost("regulations")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<RegulationDocumentDto>> CreateRegulation([FromBody] CreateRegulationRequest req, CancellationToken ct)
        => Created("", await disclosure.CreateRegulationAsync(User.GetUserId(), req, ct));

    [HttpPut("regulations/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<RegulationDocumentDto>> UpdateRegulation(Guid id, [FromBody] UpdateRegulationRequest req, CancellationToken ct)
        => Ok(await disclosure.UpdateRegulationAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("regulations/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<IActionResult> DeleteRegulation(Guid id, CancellationToken ct)
    {
        await disclosure.DeleteRegulationAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpGet("feedbacks")]
    [Authorize(Policy = PolicyNames.ActiveUser)]
    public async Task<ActionResult<List<FeedbackSuggestionDto>>> ListFeedbacks(CancellationToken ct)
    {
        var roles = User.GetRoles();
        var canSeeAll = roles.Contains(NtuAsset.Domain.Enums.SystemRole.INFRA_IT_ADMIN)
                        || roles.Contains(NtuAsset.Domain.Enums.SystemRole.RECTOR)
                        || roles.Contains(NtuAsset.Domain.Enums.SystemRole.FINANCE_STAFF)
                        || roles.Contains(NtuAsset.Domain.Enums.SystemRole.AUDITOR);
        return Ok(await disclosure.ListFeedbacksAsync(canSeeAll ? null : User.GetUserId(), ct));
    }

    [HttpGet("feedbacks/{id:guid}")]
    [Authorize(Policy = PolicyNames.ActiveUser)]
    public async Task<ActionResult<FeedbackSuggestionDto>> GetFeedback(Guid id, CancellationToken ct)
    {
        var roles = User.GetRoles();
        var canSeeAll = roles.Contains(NtuAsset.Domain.Enums.SystemRole.INFRA_IT_ADMIN)
                        || roles.Contains(NtuAsset.Domain.Enums.SystemRole.RECTOR)
                        || roles.Contains(NtuAsset.Domain.Enums.SystemRole.FINANCE_STAFF)
                        || roles.Contains(NtuAsset.Domain.Enums.SystemRole.AUDITOR);
        return Ok(await disclosure.GetFeedbackDetailAsync(id, canSeeAll ? null : User.GetUserId(), ct));
    }

    [HttpPost("feedbacks")]
    [Authorize(Policy = PolicyNames.ActiveUser)]
    public async Task<ActionResult<FeedbackSuggestionDto>> SubmitFeedback([FromBody] CreateFeedbackRequest req, CancellationToken ct)
        => Created("", await disclosure.SubmitFeedbackAsync(User.GetUserId(), req, ct));

    [HttpPut("feedbacks/{id:guid}")]
    [Authorize(Policy = PolicyNames.ActiveUser)]
    public async Task<ActionResult<FeedbackSuggestionDto>> UpdateFeedback(Guid id, [FromBody] UpdateFeedbackRequest req, CancellationToken ct)
    {
        var isAdmin = User.GetRoles().Contains(NtuAsset.Domain.Enums.SystemRole.INFRA_IT_ADMIN);
        return Ok(await disclosure.UpdateFeedbackAsync(User.GetUserId(), isAdmin, id, req, ct));
    }

    [HttpDelete("feedbacks/{id:guid}")]
    [Authorize(Policy = PolicyNames.ActiveUser)]
    public async Task<IActionResult> DeleteFeedback(Guid id, CancellationToken ct)
    {
        var isAdmin = User.GetRoles().Contains(NtuAsset.Domain.Enums.SystemRole.INFRA_IT_ADMIN);
        await disclosure.DeleteFeedbackAsync(User.GetUserId(), isAdmin, id, ct);
        return NoContent();
    }

    [HttpPost("feedbacks/{id:guid}/respond")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<FeedbackSuggestionDto>> RespondFeedback(Guid id, [FromBody] RespondFeedbackRequest req, CancellationToken ct)
        => Ok(await disclosure.RespondFeedbackAsync(User.GetUserId(), id, req, ct));
}
