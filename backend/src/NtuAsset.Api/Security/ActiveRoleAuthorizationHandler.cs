using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Api.Security;

public sealed class ActiveRoleRequirement(params SystemRole[] allowedRoles) : IAuthorizationRequirement
{
    public IReadOnlyList<SystemRole> AllowedRoles { get; } = allowedRoles;
}

/// <summary>
/// Kiểm tra quyền sống từ DB cho mọi request:
/// - Chặn token tạm (pwd_change_only = true) truy cập nghiệp vụ.
/// - Chặn tức thì nếu tài khoản bị khóa (is_active = false).
/// - BR-17: Chặn tức thì nếu vai trò (VD: AUDITOR tổ kiểm tra) đã hết hạn ValidTo.
/// - Đồng bộ lại ClaimTypes.Role từ DB cho HttpContext hiện tại để tránh dùng claim JWT cũ.
/// </summary>
public class ActiveRoleAuthorizationHandler(IAppDbContext db) : AuthorizationHandler<ActiveRoleRequirement>
{
    private const string LiveRolesSyncedKey = "NtuLiveRolesSynced";

    protected override async Task HandleRequirementAsync(
        AuthorizationHandlerContext context, ActiveRoleRequirement requirement)
    {
        if (context.User.Identity?.IsAuthenticated != true) return;
        if (context.User.FindFirstValue("pwd_change_only") == "true") return;

        var sub = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!Guid.TryParse(sub, out var userId)) return;

        var now = DateTimeOffset.UtcNow;
        var user = await db.Users
            .Include(u => u.UserRoles)
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user is null || !user.IsActive || user.MustChangePassword) return;

        var activeRoles = user.UserRoles
            .Where(r => r.IsCurrentlyValid(now))
            .Select(r => r.RoleCode)
            .ToHashSet();

        if (activeRoles.Count == 0) return;

        var httpCtx = context.Resource as HttpContext
            ?? (context.Resource as AuthorizationFilterContext)?.HttpContext;
        if (context.User.Identity is ClaimsIdentity primaryIdentity &&
            (httpCtx is null || httpCtx.Items.TryAdd(LiveRolesSyncedKey, true)))
        {
            foreach (var identity in context.User.Identities)
            {
                foreach (var existing in identity.FindAll(ClaimTypes.Role).ToList())
                    identity.RemoveClaim(existing);
            }

            foreach (var role in activeRoles)
                primaryIdentity.AddClaim(new Claim(ClaimTypes.Role, role.ToString()));
        }

        if (requirement.AllowedRoles.Count == 0 || requirement.AllowedRoles.Any(r => activeRoles.Contains(r)))
            context.Succeed(requirement);
    }
}

public static class PolicyNames
{
    public const string ActiveUser = "ActiveUser";
    public const string AdminOnly = "AdminOnly";
    public const string AdminOrRector = "AdminOrRector";
    public const string FinanceOrAdmin = "FinanceOrAdmin";
    public const string UnitManagerOrAdmin = "UnitManagerOrAdmin";
    public const string UnitAssetOperator = "UnitAssetOperator";
    public const string AuditOperator = "AuditOperator";
    public const string MaintenanceExecutor = "MaintenanceExecutor";
    public const string AuditViewer = "AuditViewer";
    public const string GateSecurityOrAdmin = "GateSecurityOrAdmin";
    public const string OperationalStaff = "OperationalStaff";
}

public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new UnauthorizedAccessException("Missing user identifier claim.");
        return Guid.Parse(raw);
    }

    public static Guid GetUnitId(this ClaimsPrincipal user)
    {
        var raw = user.FindFirstValue("unit_id")
            ?? throw new UnauthorizedAccessException("Missing unit_id claim.");
        return Guid.Parse(raw);
    }

    public static SystemRole[] GetRoles(this ClaimsPrincipal user) =>
        user.FindAll(ClaimTypes.Role)
            .Select(c => Enum.TryParse<SystemRole>(c.Value, out var r) ? (SystemRole?)r : null)
            .Where(r => r.HasValue)
            .Select(r => r!.Value)
            .ToArray();
}
