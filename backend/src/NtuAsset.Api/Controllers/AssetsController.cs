using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Application.Services;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api/assets")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class AssetsController(
    AssetCatalogService catalog,
    AssetLifecycleService lifecycle,
    IExportDocumentService exports) : ControllerBase
{
    private (Guid? RestrictUnit, bool CanSeeAll, bool CanSeeStateSecret) GetAssetReadScope()
    {
        var roles = User.GetRoles();
        var canSeeAll = roles.Any(r => r is SystemRole.INFRA_IT_ADMIN or SystemRole.RECTOR or SystemRole.FINANCE_STAFF or SystemRole.AUDITOR or SystemRole.LAB_COORD);
        var canSeeStateSecret = roles.Any(r => r is SystemRole.INFRA_IT_ADMIN or SystemRole.RECTOR or SystemRole.FINANCE_STAFF);
        Guid? restrictUnit = canSeeAll ? null : User.GetUnitId();
        return (restrictUnit, canSeeAll, canSeeStateSecret);
    }

    [HttpGet]
    public async Task<ActionResult<List<AssetDto>>> List(
        [FromQuery] string? search,
        [FromQuery] Guid? unitId,
        [FromQuery] AssetStatus? status,
        [FromQuery] AssetClass? assetClass,
        [FromQuery] FundingSource? fundingSource,
        CancellationToken ct)
    {
        var (restrictUnit, _, canSeeStateSecret) = GetAssetReadScope();
        return Ok(await catalog.ListAssetsAsync(search, unitId, status, assetClass, fundingSource, restrictUnit, canSeeStateSecret, ct));
    }

    [HttpGet("paged")]
    public async Task<ActionResult<PagedAssetsResponse<AssetDto>>> ListPaged([FromQuery] AssetQueryFilter filter, CancellationToken ct)
    {
        var (restrictUnit, _, canSeeStateSecret) = GetAssetReadScope();
        return Ok(await catalog.ListAssetsPagedAsync(filter, restrictUnit, canSeeStateSecret, User.GetUserId(), ct));
    }

    [HttpGet("batches")]
    public async Task<ActionResult<PagedAssetsResponse<AssetBatchSummaryDto>>> ListBatches([FromQuery] AssetQueryFilter filter, CancellationToken ct)
    {
        var (restrictUnit, _, canSeeStateSecret) = GetAssetReadScope();
        return Ok(await catalog.ListAssetBatchesPagedAsync(filter, restrictUnit, canSeeStateSecret, User.GetUserId(), ct));
    }

    [HttpPost("batch")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<CreateAssetBatchResult>> CreateBatch([FromBody] CreateAssetBatchRequest req, CancellationToken ct)
    {
        var created = await catalog.CreateAssetBatchAsync(User.GetUserId(), req, ct);
        return Created("", created);
    }

    [HttpGet("export/summary-excel")]
    public async Task<IActionResult> ExportSummaryExcel([FromQuery] AssetQueryFilter filter, CancellationToken ct)
    {
        var (restrictUnit, canSeeAll, canSeeStateSecret) = GetAssetReadScope();
        var items = await catalog.ExportAssetBatchesAsync(filter, restrictUnit, canSeeStateSecret, User.GetUserId(), ct);
        var scopeTitle = filter.UnitId.HasValue ? "Theo đơn vị lọc" : canSeeAll ? "Toàn Trường Đại học Nha Trang" : "Đơn vị trực thuộc";
        var bytes = exports.ExportAssetSummaryExcel(scopeTitle, items);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "ThongKe_TaiSan_DonVi_NTU.xlsx");
    }

    [HttpGet("export/list-excel")]
    public async Task<IActionResult> ExportListExcel([FromQuery] AssetQueryFilter filter, CancellationToken ct)
    {
        var (restrictUnit, canSeeAll, canSeeStateSecret) = GetAssetReadScope();
        var items = await catalog.ExportAssetsAsync(filter, restrictUnit, canSeeStateSecret, User.GetUserId(), ct);
        var scopeTitle = filter.UnitId.HasValue ? "Theo điều kiện lọc" : canSeeAll ? "Toàn Trường Đại học Nha Trang" : "Đơn vị trực thuộc";
        var bytes = exports.ExportAssetListExcel(scopeTitle, items);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "DanhSach_TaiSan_TheoMa_NTU.xlsx");
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AssetDetailDto>> GetDetail(Guid id, CancellationToken ct)
    {
        var roles = User.GetRoles();
        var canSeeAll = roles.Any(r => r is SystemRole.INFRA_IT_ADMIN or SystemRole.RECTOR or SystemRole.FINANCE_STAFF or SystemRole.AUDITOR or SystemRole.LAB_COORD);
        var canSeeStateSecret = roles.Any(r => r is SystemRole.INFRA_IT_ADMIN or SystemRole.RECTOR or SystemRole.FINANCE_STAFF);
        Guid? restrictUnit = canSeeAll ? null : User.GetUnitId();
        return Ok(await catalog.GetAssetDetailAsync(id, restrictUnit, canSeeStateSecret, ct));
    }

    [HttpGet("by-qr/{qrCode}")]
    public async Task<ActionResult<AssetDto>> GetByQr(string qrCode, CancellationToken ct)
    {
        var roles = User.GetRoles();
        var canSeeAll = roles.Any(r => r is SystemRole.INFRA_IT_ADMIN or SystemRole.RECTOR or SystemRole.FINANCE_STAFF or SystemRole.AUDITOR or SystemRole.LAB_COORD);
        var canSeeStateSecret = roles.Any(r => r is SystemRole.INFRA_IT_ADMIN or SystemRole.RECTOR or SystemRole.FINANCE_STAFF);
        Guid? restrictUnit = canSeeAll ? null : User.GetUnitId();
        return Ok(await catalog.GetByQrCodeAsync(qrCode, restrictUnit, canSeeStateSecret, ct));
    }

    [HttpPost]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AssetDto>> CreateInStock([FromBody] CreateAssetRequest req, CancellationToken ct)
    {
        var created = await catalog.CreateAssetInStockAsync(User.GetUserId(), req, ct);
        return CreatedAtAction(nameof(GetDetail), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AssetDto>> Update(Guid id, [FromBody] UpdateAssetRequest req, CancellationToken ct)
        => Ok(await catalog.UpdateAssetAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await catalog.DeleteAssetAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}/documents/{docId:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteDocument(Guid id, Guid docId, CancellationToken ct)
    {
        await catalog.DeleteDocumentAsync(User.GetUserId(), id, docId, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/allocate")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AllocateAssetResult>> Allocate(Guid id, [FromBody] AllocateAssetRequest req, CancellationToken ct)
        => Ok(await lifecycle.AllocateFromStockAsync(User.GetUserId(), id, req, ct));

    [HttpPost("{id:guid}/reclaim")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<AssetDto>> Reclaim(Guid id, [FromBody] ReclaimAssetRequest req, CancellationToken ct)
        => Ok(await lifecycle.ReclaimAssetAsync(User.GetUserId(), id, req, ct));

    [HttpPost("{id:guid}/revaluations")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<AssetRevaluationDto>> Revalue(Guid id, [FromBody] CreateRevaluationRequest req, CancellationToken ct)
        => Created("", await catalog.RevalueAssetAsync(User.GetUserId(), id, req, ct));

    [HttpPost("{id:guid}/documents")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<AssetDocumentDto>> AddDocument(Guid id, [FromBody] AddAssetDocumentRequest req, CancellationToken ct)
    {
        var (_, _, canSeeStateSecret) = GetAssetReadScope();
        Guid? writeRestrictUnit = canSeeStateSecret ? null : User.GetUnitId();
        return Created("", await catalog.AddDocumentAsync(User.GetUserId(), id, req, writeRestrictUnit, canSeeStateSecret, ct));
    }

    [HttpGet("import-template")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public IActionResult DownloadImportTemplate()
    {
        var bytes = catalog.GetAssetImportTemplate();
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Mau_DongBo_TaiSan_NTU.xlsx");
    }

    [HttpPost("import")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<BulkImportAssetsResult>> BulkImport(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { errorCode = "EMPTY_FILE", detail = "Vui lòng chọn file Excel (.xlsx)." });
        if (file.Length > 10 * 1024 * 1024)
            return BadRequest(new { errorCode = "FILE_TOO_LARGE", detail = "Kích thước file tối đa 10MB." });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".xlsx")
            return BadRequest(new { errorCode = "INVALID_FILE_TYPE", detail = "Chỉ chấp nhận file Excel (.xlsx)." });

        await using var stream = file.OpenReadStream();
        if (!await HasZipSignatureAsync(stream, ct))
            return BadRequest(new { errorCode = "INVALID_FILE_SIGNATURE", detail = "Nội dung file không phải định dạng .xlsx hợp lệ." });
        stream.Position = 0;
        return Ok(await catalog.BulkImportAssetsAsync(User.GetUserId(), stream, ct));
    }

    private static async Task<bool> HasZipSignatureAsync(Stream stream, CancellationToken ct)
    {
        var header = new byte[4];
        var read = await stream.ReadAsync(header.AsMemory(0, 4), ct);
        return read == 4 && header[0] == 0x50 && header[1] == 0x4B &&
            ((header[2] == 0x03 && header[3] == 0x04) ||
             (header[2] == 0x05 && header[3] == 0x06) ||
             (header[2] == 0x07 && header[3] == 0x08));
    }
}
