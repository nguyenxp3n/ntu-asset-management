using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class InventoryController(InventoryService inventory) : ControllerBase
{
    [HttpGet("consumables")]
    public async Task<ActionResult<List<ConsumableBatchDto>>> ListConsumables(CancellationToken ct)
        => Ok(await inventory.ListConsumablesAsync(ct));

    [HttpGet("consumables/{id:guid}")]
    public async Task<ActionResult<ConsumableBatchDetailDto>> GetConsumable(Guid id, CancellationToken ct)
        => Ok(await inventory.GetConsumableDetailAsync(id, ct));

    [HttpPost("consumables")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<ConsumableBatchDto>> CreateConsumable([FromBody] CreateConsumableRequest req, CancellationToken ct)
        => Created("", await inventory.CreateConsumableAsync(User.GetUserId(), req, ct));

    [HttpPut("consumables/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<ConsumableBatchDto>> UpdateConsumable(Guid id, [FromBody] UpdateConsumableRequest req, CancellationToken ct)
        => Ok(await inventory.UpdateConsumableAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("consumables/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteConsumable(Guid id, CancellationToken ct)
    {
        await inventory.DeleteConsumableAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("consumables/{id:guid}/use")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<ConsumableBatchDto>> UseConsumable(Guid id, [FromBody] UseConsumableRequest req, CancellationToken ct)
        => Ok(await inventory.UseConsumableAsync(User.GetUserId(), id, req, ct));

    [HttpPost("consumables/{id:guid}/dispose-expired")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<ConsumableBatchDto>> DisposeExpired(Guid id, [FromBody] DisposeExpiredConsumableRequest req, CancellationToken ct)
        => Ok(await inventory.DisposeExpiredConsumableAsync(User.GetUserId(), id, req, ct));

    [HttpGet("consumables/finance-confirmers")]
    [Authorize(Policy = PolicyNames.FinanceOrAdmin)]
    public async Task<ActionResult<List<AssignableUserDto>>> ListFinanceConfirmers(CancellationToken ct)
        => Ok(await inventory.ListFinanceConfirmersAsync(ct));

    [HttpGet("licenses")]
    public async Task<ActionResult<List<SoftwareLicenseDto>>> ListLicenses(CancellationToken ct)
        => Ok(await inventory.ListLicensesAsync(ct));

    [HttpGet("licenses/{id:guid}")]
    public async Task<ActionResult<SoftwareLicenseDetailDto>> GetLicense(Guid id, CancellationToken ct)
        => Ok(await inventory.GetLicenseDetailAsync(id, ct));

    [HttpPost("licenses")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<SoftwareLicenseDto>> CreateLicense([FromBody] CreateLicenseRequest req, CancellationToken ct)
        => Created("", await inventory.CreateLicenseAsync(User.GetUserId(), req, ct));

    [HttpPut("licenses/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<SoftwareLicenseDto>> UpdateLicense(Guid id, [FromBody] UpdateLicenseRequest req, CancellationToken ct)
        => Ok(await inventory.UpdateLicenseAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("licenses/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteLicense(Guid id, CancellationToken ct)
    {
        await inventory.DeleteLicenseAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpPost("licenses/{id:guid}/assign")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<ActionResult<SoftwareLicenseDto>> AssignSeat(Guid id, [FromBody] AssignLicenseRequest req, CancellationToken ct)
        => Ok(await inventory.AssignLicenseSeatAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("licenses/{id:guid}/assignments/{assignmentId:guid}")]
    [Authorize(Policy = PolicyNames.UnitManagerOrAdmin)]
    public async Task<IActionResult> UnassignSeat(Guid id, Guid assignmentId, CancellationToken ct)
    {
        await inventory.UnassignLicenseSeatAsync(User.GetUserId(), id, assignmentId, ct);
        return NoContent();
    }
}
