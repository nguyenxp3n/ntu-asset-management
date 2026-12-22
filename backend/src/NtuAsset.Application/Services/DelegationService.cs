using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

/// <summary>
/// BR-16 (Điều 11.2.a QĐ 686): Quản lý ủy quyền phê duyệt từ Hiệu trưởng cho Phó Hiệu trưởng.
/// </summary>
public class DelegationService(IAppDbContext db, IAuditLogService audit)
{
    private static readonly HashSet<string> AllowedScopes =
        ["ALL", "TRANSFER", "DISPOSAL", "PROCUREMENT", "AUDIT_ADJUSTMENT", "EXPLOITATION"];

    public async Task<List<DelegationDto>> ListAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var items = await db.ApproverDelegations
            .Include(d => d.Delegator)
            .Include(d => d.Delegate)
            .OrderByDescending(d => d.CreatedAt)
            .ToListAsync(ct);

        return items.Select(d => Map(d, now)).ToList();
    }

    public async Task<DelegationDto> GetDetailAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await db.ApproverDelegations
            .Include(d => d.Delegator)
            .Include(d => d.Delegate)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new DomainException("DELEGATION_NOT_FOUND", "Không tìm thấy bản ghi ủy quyền.", 404);
        return Map(entity, DateTimeOffset.UtcNow);
    }

    public async Task<DelegationDto> UpdateAsync(Guid actorId, Guid id, UpdateDelegationRequest request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Scope))
            throw new DomainException("BR_16_INVALID_SCOPE", "Phạm vi ủy quyền không được để trống.", 400);
        var scope = request.Scope.Trim().ToUpperInvariant();
        if (!AllowedScopes.Contains(scope))
            throw new DomainException("BR_16_INVALID_SCOPE", $"Phạm vi ủy quyền '{scope}' không hợp lệ.", 400);
        if (request.ValidTo <= request.ValidFrom)
            throw new DomainException("BR_16_INVALID_TIME", "Thời hạn kết thúc ủy quyền phải sau thời gian bắt đầu.", 400);

        var entity = await db.ApproverDelegations
            .Include(d => d.Delegator)
            .Include(d => d.Delegate)
            .FirstOrDefaultAsync(d => d.Id == id, ct)
            ?? throw new DomainException("DELEGATION_NOT_FOUND", "Không tìm thấy bản ghi ủy quyền.", 404);

        if (entity.IsRevoked)
            throw new DomainException("DELEGATION_REVOKED", "Không thể sửa ủy quyền đã bị thu hồi.", 422);

        var before = new { entity.Scope, entity.DecisionRefNo, entity.ValidFrom, entity.ValidTo };
        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.Scope = scope;
            entity.DecisionRefNo = request.DecisionRefNo?.Trim();
            entity.ValidFrom = request.ValidFrom;
            entity.ValidTo = request.ValidTo;
            entity.UpdatedAt = DateTimeOffset.UtcNow;

            audit.StageLog("ApproverDelegation", entity.Id, "UPDATE_DELEGATION", actorId,
                before: before,
                after: new { entity.Scope, entity.DecisionRefNo, entity.ValidFrom, entity.ValidTo },
                documentRefNo: entity.DecisionRefNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return Map(entity, DateTimeOffset.UtcNow);
    }

    public async Task<DelegationDto> CreateAsync(Guid actorId, CreateDelegationRequest request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Scope))
            throw new DomainException("BR_16_INVALID_SCOPE", "Phạm vi ủy quyền không được để trống.", 400);
        var scope = request.Scope.Trim().ToUpperInvariant();
        if (!AllowedScopes.Contains(scope))
            throw new DomainException("BR_16_INVALID_SCOPE", $"Phạm vi ủy quyền '{scope}' không hợp lệ.", 400);

        if (request.DelegatorId == request.DelegateId)
            throw new DomainException("BR_16_SELF_DELEGATE", "Không thể tự ủy quyền cho chính mình.", 400);

        if (request.ValidTo <= request.ValidFrom)
            throw new DomainException("BR_16_INVALID_TIME", "Thời hạn kết thúc ủy quyền phải sau thời gian bắt đầu.", 400);

        var delegator = await db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.Id == request.DelegatorId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy người ủy quyền.", 404);

        var now = DateTimeOffset.UtcNow;
        if (!delegator.UserRoles.Any(r => r.RoleCode == SystemRole.RECTOR && r.IsCurrentlyValid(now)))
            throw new DomainException("BR_16_DELEGATOR_NOT_RECTOR", "Người ủy quyền bắt buộc phải giữ vai trò Hiệu trưởng/Ban Giám hiệu (RECTOR).", 422);

        var delegateUser = await db.Users.FirstOrDefaultAsync(u => u.Id == request.DelegateId && u.IsActive, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy người được ủy quyền đang hoạt động.", 404);

        var entity = new ApproverDelegation
        {
            DelegatorId = delegator.Id,
            Delegator = delegator,
            DelegateId = delegateUser.Id,
            Delegate = delegateUser,
            Scope = scope,
            DecisionRefNo = request.DecisionRefNo?.Trim(),
            ValidFrom = request.ValidFrom,
            ValidTo = request.ValidTo,
            IsRevoked = false
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(entity);
            audit.StageLog("ApproverDelegation", entity.Id, "CREATE_DELEGATION", actorId,
                after: new
                {
                    Delegator = delegator.EmployeeCode,
                    Delegate = delegateUser.EmployeeCode,
                    entity.Scope,
                    entity.DecisionRefNo,
                    entity.ValidFrom,
                    entity.ValidTo
                },
                documentRefNo: entity.DecisionRefNo);
            await db.SaveChangesAsync(token);
        }, ct);

        return Map(entity, now);
    }

    public async Task RevokeAsync(Guid actorId, Guid delegationId, CancellationToken ct = default)
    {
        var entity = await db.ApproverDelegations.FirstOrDefaultAsync(d => d.Id == delegationId, ct)
            ?? throw new DomainException("DELEGATION_NOT_FOUND", "Không tìm thấy bản ghi ủy quyền.", 404);

        if (entity.IsRevoked) return;

        await db.ExecuteInTransactionAsync(async token =>
        {
            entity.IsRevoked = true;
            entity.UpdatedAt = DateTimeOffset.UtcNow;
            audit.StageLog("ApproverDelegation", entity.Id, "REVOKE_DELEGATION", actorId,
                before: new { IsRevoked = false },
                after: new { IsRevoked = true },
                documentRefNo: entity.DecisionRefNo);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<Guid?> ResolveDelegatorForApprovalAsync(Guid currentUserId, string requiredScope, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var active = await db.ApproverDelegations
            .FirstOrDefaultAsync(d =>
                d.DelegateId == currentUserId &&
                !d.IsRevoked &&
                d.ValidFrom <= now &&
                d.ValidTo >= now &&
                (d.Scope == "ALL" || d.Scope == requiredScope), ct);

        return active?.DelegatorId;
    }

    private static DelegationDto Map(ApproverDelegation d, DateTimeOffset now) =>
        new(
            d.Id,
            d.DelegatorId,
            d.Delegator.EmployeeCode,
            d.Delegator.FullName,
            d.DelegateId,
            d.Delegate.EmployeeCode,
            d.Delegate.FullName,
            d.Scope,
            d.DecisionRefNo,
            d.ValidFrom,
            d.ValidTo,
            d.IsRevoked,
            d.IsActiveAt(now));
}
