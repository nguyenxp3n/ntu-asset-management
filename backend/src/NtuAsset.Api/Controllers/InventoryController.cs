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
public class InventoryController(InventoryService inventory) : ControllerBase
{
    private bool IsGlobalInventoryActor()
    {
        var roles = User.GetRoles();
        return roles.Contains(SystemRole.INFRA_IT_ADMIN)
            || roles.Contains(SystemRole.RECTOR)
            || roles.Contains(SystemRole.FINANCE_STAFF);
    }

    private bool CanReadAllInventory()
        => IsGlobalInventoryActor() || User.GetRoles().Contains(SystemRole.AUDITOR);

    private Guid? GetReadRestrictUnitId() => CanReadAllInventory() ? null : User.GetUnitId();
    private Guid? GetWriteRestrictUnitId() => IsGlobalInventoryActor() ? null : User.GetUnitId();

    [HttpGet("consumables")]
    public async Task<ActionResult<List<ConsumableBatchDto>>> ListConsumables(CancellationToken ct)
        => Ok(await inventory.ListConsumablesAsync(GetReadRestrictUnitId(), ct));

    [HttpGet("consumables/{id:guid}")]
    public async Task<ActionResult<ConsumableBatchDetailDto>> GetConsumable(Guid id, CancellationToken ct)
        => Ok(await inventory.GetConsumableDetailAsync(id, GetReadRestrictUnitId(), ct));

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
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<ConsumableBatchDto>> UseConsumable(Guid id, [FromBody] UseConsumableRequest req, CancellationToken ct)
        => Ok(await inventory.UseConsumableAsync(User.GetUserId(), id, req, GetWriteRestrictUnitId(), ct));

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
        => Ok(await inventory.ListLicensesAsync(GetReadRestrictUnitId(), ct));

    [HttpGet("licenses/{id:guid}")]
    public async Task<ActionResult<SoftwareLicenseDetailDto>> GetLicense(Guid id, CancellationToken ct)
        => Ok(await inventory.GetLicenseDetailAsync(id, GetReadRestrictUnitId(), IsGlobalInventoryActor(), ct));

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
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<ActionResult<SoftwareLicenseDto>> AssignSeat(Guid id, [FromBody] AssignLicenseRequest req, CancellationToken ct)
        => Ok(await inventory.AssignLicenseSeatAsync(User.GetUserId(), id, req, GetWriteRestrictUnitId(), IsGlobalInventoryActor(), ct));

    [HttpDelete("licenses/{id:guid}/assignments/{assignmentId:guid}")]
    [Authorize(Policy = PolicyNames.UnitAssetOperator)]
    public async Task<IActionResult> UnassignSeat(Guid id, Guid assignmentId, CancellationToken ct)
    {
        await inventory.UnassignLicenseSeatAsync(User.GetUserId(), id, assignmentId, GetWriteRestrictUnitId(), ct);
        return NoContent();
    }
}
