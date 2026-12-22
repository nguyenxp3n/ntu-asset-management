using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api")]
[Authorize(Policy = PolicyNames.ActiveUser)]
public class CatalogController(AssetCatalogService catalog) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<ActionResult<List<AssetCategoryDto>>> ListCategories(CancellationToken ct)
        => Ok(await catalog.ListCategoriesAsync(ct));

    [HttpGet("categories/{id:guid}")]
    public async Task<ActionResult<AssetCategoryDto>> GetCategory(Guid id, CancellationToken ct)
        => Ok(await catalog.GetCategoryAsync(id, ct));

    [HttpPost("categories")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AssetCategoryDto>> CreateCategory([FromBody] CreateCategoryRequest req, CancellationToken ct)
        => Created("", await catalog.CreateCategoryAsync(User.GetUserId(), req, ct));

    [HttpPut("categories/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AssetCategoryDto>> UpdateCategory(Guid id, [FromBody] UpdateCategoryRequest req, CancellationToken ct)
        => Ok(await catalog.UpdateCategoryAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("categories/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteCategory(Guid id, CancellationToken ct)
    {
        await catalog.DeleteCategoryAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpGet("quotas")]
    public async Task<ActionResult<List<QuotaStandardDto>>> ListQuotas(CancellationToken ct)
        => Ok(await catalog.ListQuotasAsync(ct));

    [HttpGet("quotas/{id:guid}")]
    public async Task<ActionResult<QuotaStandardDto>> GetQuota(Guid id, CancellationToken ct)
        => Ok(await catalog.GetQuotaAsync(id, ct));

    [HttpPost("quotas")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<QuotaStandardDto>> CreateQuota([FromBody] CreateQuotaRequest req, CancellationToken ct)
        => Created("", await catalog.CreateQuotaAsync(User.GetUserId(), req, ct));

    [HttpPut("quotas/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<QuotaStandardDto>> UpdateQuota(Guid id, [FromBody] UpdateQuotaRequest req, CancellationToken ct)
        => Ok(await catalog.UpdateQuotaAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("quotas/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteQuota(Guid id, CancellationToken ct)
    {
        await catalog.DeleteQuotaAsync(User.GetUserId(), id, ct);
        return NoContent();
    }

    [HttpGet("models")]
    public async Task<ActionResult<List<AssetModelDto>>> ListModels(CancellationToken ct)
        => Ok(await catalog.ListModelsAsync(ct));

    [HttpGet("models/{id:guid}")]
    public async Task<ActionResult<AssetModelDto>> GetModel(Guid id, CancellationToken ct)
        => Ok(await catalog.GetModelAsync(id, ct));

    [HttpPost("models")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AssetModelDto>> CreateModel([FromBody] CreateModelRequest req, CancellationToken ct)
        => Created("", await catalog.CreateModelAsync(User.GetUserId(), req, ct));

    [HttpPut("models/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<ActionResult<AssetModelDto>> UpdateModel(Guid id, [FromBody] UpdateModelRequest req, CancellationToken ct)
        => Ok(await catalog.UpdateModelAsync(User.GetUserId(), id, req, ct));

    [HttpDelete("models/{id:guid}")]
    [Authorize(Policy = PolicyNames.AdminOnly)]
    public async Task<IActionResult> DeleteModel(Guid id, CancellationToken ct)
    {
        await catalog.DeleteModelAsync(User.GetUserId(), id, ct);
        return NoContent();
    }
}
