using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api/admin/users")]
[Authorize(Policy = PolicyNames.AdminOnly)]
public class AdminUsersController(AdminUserService adminUserService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AdminUserDto>>> List(
        [FromQuery] string? search,
        [FromQuery] Guid? unitId,
        [FromQuery] SystemRole? role,
        [FromQuery] bool? isActive,
        CancellationToken ct)
        => Ok(await adminUserService.ListUsersAsync(search, unitId, role, isActive, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AdminUserDto>> GetDetail(Guid id, CancellationToken ct)
        => Ok(await adminUserService.GetUserDetailAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<CreateUserResult>> Create([FromBody] CreateUserRequest request, CancellationToken ct)
    {
        var result = await adminUserService.CreateUserAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(GetDetail), new { id = result.User.Id }, result);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AdminUserDto>> Update(Guid id, [FromBody] UpdateUserRequest request, CancellationToken ct)
        => Ok(await adminUserService.UpdateUserAsync(User.GetUserId(), id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await adminUserService.DeleteUserAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/reset-password")]
    public async Task<ActionResult<ResetPasswordResult>> ResetPassword(
        Guid id, [FromBody] ResetPasswordRequest request, CancellationToken ct)
        => Ok(await adminUserService.ResetPasswordAsync(User.GetUserId(), id, request, ct));

    [HttpPatch("{id:guid}/status")]
    public async Task<ActionResult<AdminUserDto>> ToggleStatus(
        Guid id, [FromBody] ToggleUserStatusRequest request, CancellationToken ct)
        => Ok(await adminUserService.ToggleStatusAsync(User.GetUserId(), id, request, ct));

    [HttpGet("import-template")]
    public IActionResult DownloadImportTemplate()
    {
        var bytes = adminUserService.GetImportTemplate();
        return File(bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            "Mau_Nhap_TaiKhoan_NTU.xlsx");
    }

    [HttpPost("import")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<BulkImportUsersResult>> ImportExcel(IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return BadRequest(new { errorCode = "EMPTY_FILE", detail = "Vui lòng chọn file Excel (.xlsx)." });
        if (file.Length > 10 * 1024 * 1024)
            return BadRequest(new { errorCode = "FILE_TOO_LARGE", detail = "Kích thước file tối đa 10MB." });
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext != ".xlsx")
            return BadRequest(new { errorCode = "INVALID_FILE_TYPE", detail = "Chỉ chấp nhận file Excel (.xlsx)." });

        await using var stream = file.OpenReadStream();
        var header = new byte[4];
        var read = await stream.ReadAsync(header.AsMemory(0, 4), ct);
        if (read != 4 || header[0] != 0x50 || header[1] != 0x4B ||
            !((header[2] == 0x03 && header[3] == 0x04) ||
              (header[2] == 0x05 && header[3] == 0x06) ||
              (header[2] == 0x07 && header[3] == 0x08)))
            return BadRequest(new { errorCode = "INVALID_FILE_SIGNATURE", detail = "Nội dung file không phải định dạng .xlsx hợp lệ." });
        stream.Position = 0;

        var result = await adminUserService.ImportUsersExcelAsync(User.GetUserId(), stream, ct);
        return Ok(result);
    }
}
