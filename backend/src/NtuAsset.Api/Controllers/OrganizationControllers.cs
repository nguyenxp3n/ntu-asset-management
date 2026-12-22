using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api/org-units")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class OrganizationUnitsController(OrganizationService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<OrganizationUnitDto>>> List(CancellationToken ct)
        => Ok(await orgService.ListUnitsAsync(ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OrgUnitDetailDto>> GetDetail(Guid id, CancellationToken ct)
        => Ok(await orgService.GetUnitDetailAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<OrganizationUnitDto>> Create([FromBody] CreateOrgUnitRequest request, CancellationToken ct)
    {
        var created = await orgService.CreateUnitAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(GetDetail), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<OrganizationUnitDto>> Update(Guid id, [FromBody] UpdateOrgUnitRequest request, CancellationToken ct)
        => Ok(await orgService.UpdateUnitAsync(User.GetUserId(), id, request, ct));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await orgService.DeleteUnitAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/locations")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class LocationsController(OrganizationService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<LocationDto>>> List([FromQuery] Guid? unitId, CancellationToken ct)
        => Ok(await orgService.ListLocationsAsync(unitId, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LocationDetailDto>> GetDetail(Guid id, CancellationToken ct)
        => Ok(await orgService.GetLocationDetailAsync(id, ct));

    [HttpPost]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<LocationDto>> Create([FromBody] CreateLocationRequest request, CancellationToken ct)
    {
        var created = await orgService.CreateLocationAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(GetDetail), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<LocationDto>> Update(Guid id, [FromBody] UpdateLocationRequest request, CancellationToken ct)
        => Ok(await orgService.UpdateLocationAsync(User.GetUserId(), id, request, ct));

    [HttpDelete("{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await orgService.DeleteLocationAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = PolicyNames.AuditViewer)]
public class AuditLogsController(OrganizationService orgService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<AuditLogDto>>> List([FromQuery] int take = 100, CancellationToken ct = default)
        => Ok(await orgService.ListAuditLogsAsync(take, ct));
}
