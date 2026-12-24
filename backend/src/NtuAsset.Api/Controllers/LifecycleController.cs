using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class LifecycleController(AssetLifecycleService lifecycle) : ControllerBase
{
    private bool IsGlobalLifecycleActor()
    {
        var roles = User.GetRoles();
        return roles.Contains(SystemRole.INFRA_IT_ADMIN)
            || roles.Contains(SystemRole.RECTOR)
            || roles.Contains(SystemRole.FINANCE_STAFF);
    }

    private bool CanReadAllLifecycle()
    {
        var roles = User.GetRoles();
        return IsGlobalLifecycleActor() || roles.Contains(SystemRole.AUDITOR);
    }

    private bool CanCreateInterUnitTransfer()
    {
        var roles = User.GetRoles();
        return IsGlobalLifecycleActor() || roles.Contains(SystemRole.UNIT_MANAGER);
    }

    private Guid? GetReadRestrictUnitId() => CanReadAllLifecycle() ? null : User.GetUnitId();

    // === WF-04A/B: Điều chuyển ===
    [HttpGet("transfers")]
    public async Task<ActionResult<List<TransferRequestDto>>> ListTransfers(CancellationToken ct)
        => Ok(await lifecycle.ListTransfersAsync(GetReadRestrictUnitId(), IsGlobalLifecycleActor(), ct));

    [HttpGet("transfers/{id:guid}")]
    public async Task<ActionResult<TransferRequestDto>> GetTransfer(Guid id, CancellationToken ct)
        => Ok(await lifecycle.GetTransferDetailAsync(id, GetReadRestrictUnitId(), IsGlobalLifecycleActor(), ct));

    [HttpPost("transfers")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<TransferRequestDto>> CreateTransfer([FromBody] CreateTransferRequest req, CancellationToken ct)
    {
        var created = await lifecycle.CreateTransferAsync(
            User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), req, CanCreateInterUnitTransfer(), IsGlobalLifecycleActor(), ct);
        return Created("", created);
    }

    [HttpPut("transfers/{id:guid}")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<TransferRequestDto>> UpdateTransfer(Guid id, [FromBody] UpdateTransferRequest req, CancellationToken ct)
        => Ok(await lifecycle.UpdateTransferAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, req, CanCreateInterUnitTransfer(), IsGlobalLifecycleActor(), ct));

    [HttpDelete("transfers/{id:guid}")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<IActionResult> DeleteTransfer(Guid id, CancellationToken ct)
    {
        await lifecycle.DeleteTransferAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, CanCreateInterUnitTransfer(), IsGlobalLifecycleActor(), ct);
        return NoContent();
    }

    [HttpPost("transfers/{id:guid}/approve")]
    public async Task<ActionResult<TransferRequestDto>> ApproveTransfer(Guid id, CancellationToken ct)
    {
        var isRector = User.GetRoles().Contains(SystemRole.RECTOR);
        return Ok(await lifecycle.ApproveInterUnitTransferAsync(User.GetUserId(), isRector, id, ct));
    }

    [HttpPost("transfers/{id:guid}/confirm-handover")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<TransferRequestDto>> ConfirmHandover(Guid id, CancellationToken ct)
        => Ok(await lifecycle.ConfirmInterUnitHandoverAsync(User.GetUserId(), id, ct));

    [HttpPost("transfers/bulk-minute")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<TransferRequestDto>> CreateBulkMinute([FromBody] CreateBulkTransferMinuteRequest req, CancellationToken ct)
    {
        var created = await lifecycle.CreateBulkTransferMinuteAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), req, IsGlobalLifecycleActor(), ct);
        return Created("", created);
    }

    [HttpPost("transfers/{id:guid}/items")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<TransferRequestDto>> AddMinuteItems(Guid id, [FromBody] AddTransferMinuteItemsRequest req, CancellationToken ct)
        => Ok(await lifecycle.AddMinuteItemsAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, req, IsGlobalLifecycleActor(), ct));

    [HttpDelete("transfers/{id:guid}/items/{itemId:guid}")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<TransferRequestDto>> RemoveMinuteItem(Guid id, Guid itemId, CancellationToken ct)
        => Ok(await lifecycle.RemoveMinuteItemAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, itemId, CanCreateInterUnitTransfer(), IsGlobalLifecycleActor(), ct));

    [HttpPost("transfers/{id:guid}/lock")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<TransferRequestDto>> SetMinuteLock(Guid id, [FromQuery] bool locked = true, CancellationToken ct = default)
        => Ok(await lifecycle.SetMinuteLockAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, locked, ct));

    [HttpGet("transfers/unit-managers")]
    public async Task<ActionResult<List<UnitAssetManagerDto>>> ListUnitManagers([FromQuery] Guid? unitId, CancellationToken ct)
        => Ok(await lifecycle.ListUnitAssetManagersAsync(unitId, ct));

    [HttpGet("transfers/assignable-users")]
    public async Task<ActionResult<List<AssignableUserDto>>> ListAssignableUsers([FromQuery] Guid? unitId, CancellationToken ct)
    {
        var roles = User.GetRoles();
        var canViewAll = roles.Contains(SystemRole.INFRA_IT_ADMIN)
                         || roles.Contains(SystemRole.RECTOR)
                         || roles.Contains(SystemRole.FINANCE_STAFF);
        var scopedUnitId = canViewAll ? unitId : User.GetUnitId();
        return Ok(await lifecycle.ListAssignableUsersAsync(scopedUnitId, ct));
    }

    [HttpPost("transfers/{id:guid}/signed-minute")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<TransferRequestDto>> UploadSignedMinute(Guid id, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { errorCode = "EMPTY_FILE", detail = "Vui lòng chọn file biên bản đã ký (.pdf, .png, .jpg)." });
        if (file.Length > 10 * 1024 * 1024)
            return BadRequest(new { errorCode = "FILE_TOO_LARGE", detail = "Kích thước file tối đa 10MB." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".pdf" or ".png" or ".jpg" or ".jpeg"))
            return BadRequest(new { errorCode = "INVALID_FILE_TYPE", detail = "Chỉ chấp nhận file PDF, PNG hoặc JPG." });

        await using var input = file.OpenReadStream();
        if (!await HasValidMinuteSignatureAsync(input, ext, ct))
            return BadRequest(new { errorCode = "INVALID_FILE_SIGNATURE", detail = "Nội dung file không khớp định dạng PDF/PNG/JPG." });
        input.Position = 0;

        var configuredDir = HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Storage:MinutesDir"];
        var dir = string.IsNullOrWhiteSpace(configuredDir)
            ? Path.Combine(AppContext.BaseDirectory, "App_Data", "minutes")
            : configuredDir;
        Directory.CreateDirectory(dir);
        var safeName = $"{id:N}_{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}{ext}";
        var fullPath = Path.Combine(dir, safeName);
        await using (var fs = System.IO.File.Create(fullPath))
            await input.CopyToAsync(fs, ct);

        try
        {
            return Ok(await lifecycle.AttachSignedMinuteAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, Path.GetFileName(file.FileName), fullPath, CanCreateInterUnitTransfer(), IsGlobalLifecycleActor(), ct));
        }
        catch
        {
            if (System.IO.File.Exists(fullPath)) System.IO.File.Delete(fullPath);
            throw;
        }
    }

    private static async Task<bool> HasValidMinuteSignatureAsync(Stream stream, string ext, CancellationToken ct)
    {
        var header = new byte[8];
        var read = await stream.ReadAsync(header.AsMemory(0, header.Length), ct);
        return ext switch
        {
            ".pdf" => read >= 4 && header[0] == 0x25 && header[1] == 0x50 && header[2] == 0x44 && header[3] == 0x46,
            ".png" => read >= 8 && header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47,
            ".jpg" or ".jpeg" => read >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,
            _ => false
        };
    }

    [HttpGet("transfers/{id:guid}/signed-minute")]
    public async Task<IActionResult> DownloadSignedMinute(Guid id, CancellationToken ct)
    {
        var (fileName, filePath) = await lifecycle.GetSignedMinuteFileAsync(User.GetUnitId(), CanReadAllLifecycle(), IsGlobalLifecycleActor(), id, ct);
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        var mime = ext switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            _ => "application/octet-stream"
        };
        return PhysicalFile(filePath, mime, fileName);
    }

    [HttpDelete("transfers/{id:guid}/signed-minute")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<TransferRequestDto>> DeleteSignedMinute(Guid id, CancellationToken ct)
        => Ok(await lifecycle.RemoveSignedMinuteAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, CanCreateInterUnitTransfer(), IsGlobalLifecycleActor(), ct));

    // === WF-06: Thanh lý / Bán / Tiêu hủy ===
    [HttpGet("disposals")]
    public async Task<ActionResult<List<DisposalRequestDto>>> ListDisposals(CancellationToken ct)
        => Ok(await lifecycle.ListDisposalsAsync(GetReadRestrictUnitId(), IsGlobalLifecycleActor(), ct));

    [HttpGet("disposals/{id:guid}")]
    public async Task<ActionResult<DisposalRequestDto>> GetDisposal(Guid id, CancellationToken ct)
        => Ok(await lifecycle.GetDisposalDetailAsync(id, GetReadRestrictUnitId(), IsGlobalLifecycleActor(), ct));

    [HttpPost("disposals")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<DisposalRequestDto>> CreateDisposal([FromBody] CreateDisposalRequest req, CancellationToken ct)
        => Created("", await lifecycle.CreateDisposalAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), req, ct));

    [HttpPut("disposals/{id:guid}")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<DisposalRequestDto>> UpdateDisposal(Guid id, [FromBody] UpdateDisposalRequest req, CancellationToken ct)
        => Ok(await lifecycle.UpdateDisposalAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, req, ct));

    [HttpDelete("disposals/{id:guid}")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<IActionResult> DeleteDisposal(Guid id, CancellationToken ct)
    {
        await lifecycle.DeleteDisposalAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, ct);
        return NoContent();
    }

    [HttpPost("disposals/{id:guid}/approve")]
    public async Task<ActionResult<DisposalRequestDto>> ApproveDisposal(Guid id, [FromBody] ApproveDisposalRequest req, CancellationToken ct)
    {
        var isRector = User.GetRoles().Contains(SystemRole.RECTOR);
        return Ok(await lifecycle.ApproveDisposalAsync(User.GetUserId(), isRector, id, req, ct));
    }

    [HttpPost("disposals/{id:guid}/complete")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<DisposalRequestDto>> CompleteDisposal(Guid id, [FromBody] CompleteDisposalRequest req, CancellationToken ct)
        => Ok(await lifecycle.CompleteDisposalAsync(User.GetUserId(), id, req, ct));

    // === WF-10: Tái cơ cấu đơn vị (Bulk Handover) ===
    [HttpPost("org-units/restructure")]
    [Authorize(Policy = PolicyNames.AdminOrRector)]
    public async Task<ActionResult<RestructureUnitResult>> RestructureUnit([FromBody] RestructureUnitRequest req, CancellationToken ct)
        => Ok(await lifecycle.RestructureUnitAsync(User.GetUserId(), req, ct));

    // === WF-01: Kế hoạch Mua sắm / Bảo trì hằng năm ===
    [HttpGet("procurement-plans")]
    public async Task<ActionResult<List<ProcurementPlanDto>>> ListPlans(CancellationToken ct)
        => Ok(await lifecycle.ListProcurementPlansAsync(GetReadRestrictUnitId(), ct));

    [HttpGet("procurement-plans/{id:guid}")]
    public async Task<ActionResult<ProcurementPlanDto>> GetPlan(Guid id, CancellationToken ct)
        => Ok(await lifecycle.GetProcurementPlanDetailAsync(id, GetReadRestrictUnitId(), ct));

    [HttpPost("procurement-plans")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<ProcurementPlanDto>> CreatePlan([FromBody] CreateProcurementPlanRequest req, CancellationToken ct)
        => Created("", await lifecycle.CreateProcurementPlanAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), req, ct));

    [HttpPut("procurement-plans/{id:guid}")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<ProcurementPlanDto>> UpdatePlan(Guid id, [FromBody] UpdateProcurementPlanRequest req, CancellationToken ct)
        => Ok(await lifecycle.UpdateProcurementPlanAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, req, ct));

    [HttpDelete("procurement-plans/{id:guid}")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<IActionResult> DeletePlan(Guid id, CancellationToken ct)
    {
        await lifecycle.DeleteProcurementPlanAsync(User.GetUserId(), User.GetUnitId(), IsGlobalLifecycleActor(), id, ct);
        return NoContent();
    }

    [HttpPost("procurement-plans/{id:guid}/advance")]
    public async Task<ActionResult<ProcurementPlanDto>> AdvancePlan(Guid id, [FromQuery] string decision = "APPROVE", CancellationToken ct = default)
        => Ok(await lifecycle.AdvanceProcurementPlanAsync(User.GetUserId(), User.GetRoles(), id, decision, ct));
}
