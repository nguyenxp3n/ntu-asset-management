using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api/admin/delegations")]
[Authorize(Policy = PolicyNames.AdminOrRector)]
public class DelegationsController(DelegationService delegationService, AdminUserService adminUserService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<List<DelegationDto>>> List(CancellationToken ct)
        => Ok(await delegationService.ListAsync(ct));

    [HttpGet("candidates")]
    public async Task<ActionResult<List<AdminUserDto>>> ListCandidates(CancellationToken ct)
        => Ok(await adminUserService.ListUsersAsync(null, null, null, true, ct));

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<DelegationDto>> GetDetail(Guid id, CancellationToken ct)
        => Ok(await delegationService.GetDetailAsync(id, ct));

    [HttpPost]
    public async Task<ActionResult<DelegationDto>> Create([FromBody] CreateDelegationRequest request, CancellationToken ct)
    {
        var created = await delegationService.CreateAsync(User.GetUserId(), request, ct);
        return CreatedAtAction(nameof(GetDetail), new { id = created.Id }, created);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<DelegationDto>> Update(Guid id, [FromBody] UpdateDelegationRequest request, CancellationToken ct)
        => Ok(await delegationService.UpdateAsync(User.GetUserId(), id, request, ct));

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Revoke(Guid id, CancellationToken ct)
    {
        await delegationService.RevokeAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
