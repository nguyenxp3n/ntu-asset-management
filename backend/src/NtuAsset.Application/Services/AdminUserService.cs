using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.Services;

public class AdminUserService(
    IAppDbContext db,
    IPasswordHasherService hasher,
    IAuditLogService audit,
    IExcelUserImportService excelImport)
{
    public async Task<List<AdminUserDto>> ListUsersAsync(
        string? search, Guid? unitId, SystemRole? role, bool? isActive, CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var query = db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .AsQueryable();

        string? unicodeSearch = null;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var termRaw = search.Trim();
            if (IsAscii(termRaw))
            {
                var term = termRaw.ToLowerInvariant();
                query = query.Where(u =>
                    u.EmployeeCode.ToLower().Contains(term) ||
                    u.FullName.ToLower().Contains(term) ||
                    u.Email.ToLower().Contains(term));
            }
            else
            {
                unicodeSearch = termRaw;
            }
        }

        if (unitId.HasValue) query = query.Where(u => u.UnitId == unitId.Value);
        if (isActive.HasValue) query = query.Where(u => u.IsActive == isActive.Value);
        if (role.HasValue) query = query.Where(u => u.UserRoles.Any(r => r.RoleCode == role.Value));

        var users = await query.OrderBy(u => u.EmployeeCode).ToListAsync(ct);
        if (unicodeSearch is not null)
        {
            users = users.Where(u =>
                u.EmployeeCode.Contains(unicodeSearch, StringComparison.OrdinalIgnoreCase) ||
                u.FullName.Contains(unicodeSearch, StringComparison.OrdinalIgnoreCase) ||
                u.Email.Contains(unicodeSearch, StringComparison.OrdinalIgnoreCase)).ToList();
        }
        return users.Select(u => MapUser(u, now)).ToList();
    }

    public async Task<AdminUserDto> GetUserDetailAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);
        return MapUser(user, DateTimeOffset.UtcNow);
    }

    public async Task DeleteUserAsync(Guid actorId, Guid userId, CancellationToken ct = default)
    {
        if (actorId == userId)
            throw new DomainException("USER_CANNOT_SELF_DELETE", "Không thể xóa chính tài khoản đang đăng nhập.", 400);

        var user = await db.Users
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        var hasActivity =
            await db.AuditLogs.AnyAsync(a => a.ActorId == userId, ct) ||
            await db.Assets.AnyAsync(a => a.AssignedUserId == userId || a.OperatorUserId == userId, ct) ||
            await db.Locations.AnyAsync(l => l.CustodianUserId == userId, ct) ||
            await db.AssetDocuments.AnyAsync(d => d.UploadedById == userId, ct) ||
            await db.AssetRevaluations.AnyAsync(r => r.ApprovedById == userId, ct) ||
            await db.ProcurementPlans.AnyAsync(p => p.CreatedById == userId || p.ReviewedByHtId == userId || p.BudgetedByFinanceId == userId || p.ApprovedByRectorId == userId, ct) ||
            await db.TransferRequests.AnyAsync(t => t.RequestedById == userId || t.ApprovedById == userId || t.ConfirmedByHtId == userId, ct) ||
            await db.TransferMinuteItems.AnyAsync(i => i.ToAssignedUserId == userId, ct) ||
            await db.DisposalRequests.AnyAsync(d => d.RequestedById == userId || d.ApprovedById == userId, ct) ||
            await db.ConsumableTransactions.AnyAsync(t => t.ActorId == userId || t.ConfirmedByFinanceId == userId, ct) ||
            await db.LicenseAssignments.AnyAsync(l => l.UserId == userId, ct) ||
            await db.MaintenanceTickets.AnyAsync(m => m.ReportedById == userId || m.HandledByHtId == userId || m.AssignedTechnicianId == userId, ct) ||
            await db.IncidentReports.AnyAsync(i => i.ReporterId == userId, ct) ||
            await db.AuditSessions.AnyAsync(s => s.CreatedById == userId, ct) ||
            await db.AuditItems.AnyAsync(i => i.ScannedById == userId, ct) ||
            await db.AssetUsageLogs.AnyAsync(u => u.LoggedById == userId, ct) ||
            await db.GatePassLogs.AnyAsync(g => g.CarrierUserId == userId || g.SecurityUserId == userId, ct) ||
            await db.FeedbackSuggestions.AnyAsync(f => f.SubmittedById == userId, ct) ||
            await db.ApproverDelegations.AnyAsync(d => d.DelegatorId == userId || d.DelegateId == userId, ct);

        if (hasActivity)
            throw new DomainException("USER_HAS_ACTIVITY",
                "Tài khoản đã phát sinh nghiệp vụ/nhật ký kiểm toán nên không thể xóa cứng theo QĐ 686. Vui lòng dùng chức năng Khóa tài khoản.", 422);

        await db.ExecuteInTransactionAsync(async token =>
        {
            var tokens = await db.RefreshTokens.Where(t => t.UserId == userId).ToListAsync(token);
            var notifs = await db.Notifications.Where(n => n.RecipientUserId == userId).ToListAsync(token);
            db.RemoveRange(tokens);
            db.RemoveRange(notifs);
            db.RemoveRange(user.UserRoles.ToList());
            audit.StageLog("User", user.Id, "ADMIN_DELETE_USER", actorId,
                before: new { user.EmployeeCode, user.FullName, user.Email });
            db.Remove(user);
            await db.SaveChangesAsync(token);
        }, ct);
    }

    public async Task<CreateUserResult> CreateUserAsync(Guid actorId, CreateUserRequest request, CancellationToken ct = default)
    {
        var code = request.EmployeeCode.Trim().ToUpperInvariant();
        var email = request.Email.Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(email))
            throw new DomainException("USER_INVALID_INPUT", "Mã cán bộ, Họ tên và Email là bắt buộc.", 400);

        if (request.Roles is null || request.Roles.Count == 0)
            throw new DomainException("USER_ROLE_REQUIRED", "Phải gán ít nhất 1 vai trò cho tài khoản.", 400);

        ValidateRoleAssignments(request.Roles);

        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị công tác.", 404);

        bool exists;
        if (IsAscii(code) && IsAscii(email))
        {
            var codeLower = code.ToLowerInvariant();
            exists = await db.Users.AnyAsync(
                u => u.EmployeeCode.ToLower() == codeLower || u.Email.ToLower() == email, ct);
        }
        else
        {
            var existingUsers = await db.Users
                .Where(u => u.EmployeeCode.Length == code.Length || u.Email.Length == email.Length)
                .Select(u => new { u.EmployeeCode, u.Email })
                .ToListAsync(ct);
            exists = existingUsers.Any(u =>
                string.Equals(u.EmployeeCode, code, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
        }
        if (exists)
            throw new DomainException("USER_DUPLICATE", "Mã cán bộ hoặc Email đã tồn tại trên hệ thống.", 409);

        var plainPassword = string.IsNullOrWhiteSpace(request.InitialPassword)
            ? GenerateTemporaryPassword()
            : request.InitialPassword.Trim();

        if (plainPassword.Length < 8)
            throw new DomainException("AUTH_WEAK_PASSWORD", "Mật khẩu ban đầu phải có ít nhất 8 ký tự.", 400);

        var user = new User
        {
            EmployeeCode = code,
            FullName = request.FullName.Trim(),
            Email = email,
            UnitId = unit.Id,
            Unit = unit,
            IsActive = true,
            MustChangePassword = request.MustChangePassword
        };
        user.PasswordHash = hasher.HashPassword(user, plainPassword);

        foreach (var r in request.Roles)
        {
            user.UserRoles.Add(new UserRole
            {
                UserId = user.Id,
                RoleCode = r.RoleCode,
                ValidFrom = r.ValidFrom,
                ValidTo = r.ValidTo
            });
        }

        await db.ExecuteInTransactionAsync(async token =>
        {
            db.Add(user);
            audit.StageLog("User", user.Id, "ADMIN_CREATE_USER", actorId,
                after: new
                {
                    user.EmployeeCode,
                    user.FullName,
                    user.Email,
                    UnitCode = unit.Code,
                    Roles = request.Roles.Select(x => new { Role = x.RoleCode.ToString(), x.ValidFrom, x.ValidTo })
                });
            await db.SaveChangesAsync(token);
        }, ct);

        return new CreateUserResult(MapUser(user, DateTimeOffset.UtcNow), plainPassword);
    }

    public async Task<AdminUserDto> UpdateUserAsync(Guid actorId, Guid userId, UpdateUserRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.FullName) || string.IsNullOrWhiteSpace(request.Email))
            throw new DomainException("USER_INVALID_INPUT", "Họ tên và Email là bắt buộc.", 400);

        if (request.Roles is null || request.Roles.Count == 0)
            throw new DomainException("USER_ROLE_REQUIRED", "Tài khoản phải có ít nhất 1 vai trò.", 400);

        ValidateRoleAssignments(request.Roles);

        var user = await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        var email = request.Email.Trim().ToLowerInvariant();
        bool duplicateEmail;
        if (IsAscii(email))
        {
            duplicateEmail = await db.Users.AnyAsync(u => u.Id != userId && u.Email.ToLower() == email, ct);
        }
        else
        {
            var candidateEmails = await db.Users
                .Where(u => u.Id != userId && u.Email.Length == email.Length)
                .Select(u => u.Email)
                .ToListAsync(ct);
            duplicateEmail = candidateEmails.Any(e => string.Equals(e, email, StringComparison.OrdinalIgnoreCase));
        }
        if (duplicateEmail)
            throw new DomainException("USER_DUPLICATE_EMAIL", "Email đã được sử dụng bởi tài khoản khác.", 409);

        var unit = await db.OrganizationUnits.FirstOrDefaultAsync(u => u.Id == request.UnitId, ct)
            ?? throw new DomainException("ORG_UNIT_NOT_FOUND", "Không tìm thấy đơn vị công tác.", 404);

        var now = DateTimeOffset.UtcNow;
        var hadMaintExecRole = user.UserRoles.Any(r =>
            (r.RoleCode == SystemRole.ASSET_TECHNICIAN || r.RoleCode == SystemRole.INFRA_IT_ADMIN) && r.IsCurrentlyValid(now));
        var willHaveMaintExecRole = request.Roles.Any(r =>
            (r.RoleCode == SystemRole.ASSET_TECHNICIAN || r.RoleCode == SystemRole.INFRA_IT_ADMIN) &&
            (!r.ValidFrom.HasValue || r.ValidFrom.Value <= now) &&
            (!r.ValidTo.HasValue || r.ValidTo.Value >= now));

        if (user.UnitId != unit.Id)
            await EnsureNoActiveCustodyResponsibilitiesAsync(user.Id, "chuyển đơn vị công tác", ct);
        else if (hadMaintExecRole && !willHaveMaintExecRole)
            await EnsureNoActiveCustodyResponsibilitiesAsync(user.Id, "gỡ vai trò kỹ thuật viên/quản trị hạ tầng", ct);

        var beforeSnapshot = new
        {
            user.FullName,
            user.Email,
            UnitCode = user.Unit.Code,
            Roles = user.UserRoles.Select(r => new { Role = r.RoleCode.ToString(), r.ValidFrom, r.ValidTo }).ToList()
        };

        await db.ExecuteInTransactionAsync(async token =>
        {
            user.FullName = request.FullName.Trim();
            user.Email = email;
            user.UnitId = unit.Id;
            user.Unit = unit;
            user.UpdatedAt = DateTimeOffset.UtcNow;

            db.RemoveRange(user.UserRoles.ToList());
            user.UserRoles.Clear();
            foreach (var r in request.Roles)
            {
                var ur = new UserRole
                {
                    UserId = user.Id,
                    RoleCode = r.RoleCode,
                    ValidFrom = r.ValidFrom,
                    ValidTo = r.ValidTo
                };
                user.UserRoles.Add(ur);
                db.Add(ur);
            }

            audit.StageLog("User", user.Id, "ADMIN_UPDATE_USER", actorId,
                before: beforeSnapshot,
                after: new
                {
                    user.FullName,
                    user.Email,
                    UnitCode = unit.Code,
                    Roles = request.Roles.Select(r => new { Role = r.RoleCode.ToString(), r.ValidFrom, r.ValidTo }).ToList()
                });
            await db.SaveChangesAsync(token);
        }, ct);

        return MapUser(user, DateTimeOffset.UtcNow);
    }

    public async Task<ResetPasswordResult> ResetPasswordAsync(
        Guid actorId, Guid userId, ResetPasswordRequest request, CancellationToken ct = default)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        var plainNewPassword = string.IsNullOrWhiteSpace(request.NewPassword)
            ? GenerateTemporaryPassword()
            : request.NewPassword.Trim();

        if (plainNewPassword.Length < 8)
            throw new DomainException("AUTH_WEAK_PASSWORD", "Mật khẩu mới phải có ít nhất 8 ký tự.", 400);

        await db.ExecuteInTransactionAsync(async token =>
        {
            user.PasswordHash = hasher.HashPassword(user, plainNewPassword);
            if (request.MustChangePassword)
            {
                user.RequirePasswordChange();
            }
            else
            {
                user.MustChangePassword = false;
                user.UpdatedAt = DateTimeOffset.UtcNow;
            }

            var oldTokens = await db.RefreshTokens.Where(t => t.UserId == user.Id && !t.IsRevoked).ToListAsync(token);
            foreach (var t in oldTokens) t.IsRevoked = true;

            audit.StageLog("User", user.Id, "ADMIN_RESET_PASSWORD", actorId,
                after: new { user.EmployeeCode, user.MustChangePassword });
            await db.SaveChangesAsync(token);
        }, ct);

        return new ResetPasswordResult(user.Id, user.EmployeeCode, plainNewPassword);
    }

    public async Task<AdminUserDto> ToggleStatusAsync(
        Guid actorId, Guid userId, ToggleUserStatusRequest request, CancellationToken ct = default)
    {
        if (actorId == userId && !request.IsActive)
            throw new DomainException("USER_CANNOT_SELF_LOCK", "Không thể tự khóa tài khoản đang đăng nhập.", 400);

        var user = await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        if (!request.IsActive)
            await EnsureNoActiveCustodyResponsibilitiesAsync(user.Id, "khóa tài khoản", ct);

        var oldActive = user.IsActive;

        await db.ExecuteInTransactionAsync(async token =>
        {
            if (request.IsActive) user.Activate();
            else
            {
                user.Deactivate();
                var oldTokens = await db.RefreshTokens.Where(t => t.UserId == user.Id && !t.IsRevoked).ToListAsync(token);
                foreach (var t in oldTokens) t.IsRevoked = true;
            }

            audit.StageLog("User", user.Id, request.IsActive ? "ADMIN_UNLOCK_USER" : "ADMIN_LOCK_USER", actorId,
                before: new { IsActive = oldActive },
                after: new { IsActive = user.IsActive });
            await db.SaveChangesAsync(token);
        }, ct);

        return MapUser(user, DateTimeOffset.UtcNow);
    }

    private async Task EnsureNoActiveCustodyResponsibilitiesAsync(Guid userId, string actionLabel, CancellationToken ct)
    {
        var activeLocations = await db.Locations.CountAsync(l => l.IsActive && l.CustodianUserId == userId, ct);
        var activeAssets = await db.Assets.CountAsync(a =>
            a.OperatorUserId == userId &&
            a.Status != AssetStatus.LIQUIDATED &&
            a.Status != AssetStatus.DESTROYED &&
            a.Status != AssetStatus.WRITTEN_OFF, ct);
        var openTickets = await db.MaintenanceTickets.CountAsync(t =>
            t.AssignedTechnicianId == userId && t.Status == WorkflowStatus.APPROVED, ct);

        if (activeLocations > 0 || activeAssets > 0 || openTickets > 0)
        {
            throw new DomainException(
                "CUSTODIAN_HANDOVER_REQUIRED",
                $"Không thể {actionLabel} vì nhân sự vẫn đang trực tiếp phụ trách {activeLocations} phòng/vị trí, {activeAssets} thiết bị đang vận hành và {openTickets} phiếu bảo trì đang xử lý. Vui lòng bàn giao người phụ trách thay thế trước.",
                422);
        }
    }

    public async Task<BulkImportUsersResult> ImportUsersExcelAsync(Guid actorId, Stream excelStream, CancellationToken ct = default)
    {
        var rows = await excelImport.ParseUsersExcelAsync(excelStream, ct);
        var errors = new List<BulkImportErrorItem>();
        var created = new List<CreatedCredentialPreview>();

        var unitsByCode = await db.OrganizationUnits.ToDictionaryAsync(u => u.Code.ToUpperInvariant(), StringComparer.OrdinalIgnoreCase, ct);
        var existingCodes = (await db.Users.Select(u => u.EmployeeCode).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var existingEmails = (await db.Users.Select(u => u.Email).ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var row in rows)
        {
            var code = row.EmployeeCode.Trim().ToUpperInvariant();
            var email = row.Email.Trim().ToLowerInvariant();
            var unitCode = row.UnitCode.Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(row.FullName) || string.IsNullOrWhiteSpace(email))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Thiếu Mã cán bộ, Họ tên hoặc Email."));
                continue;
            }
            if (existingCodes.Contains(code) || existingEmails.Contains(email))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Trùng Mã cán bộ hoặc Email."));
                continue;
            }
            if (!unitsByCode.TryGetValue(unitCode, out var unit))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Không tìm thấy mã đơn vị '{unitCode}'."));
                continue;
            }
            if (!Enum.TryParse<SystemRole>(row.RoleCode.Trim(), ignoreCase: true, out var parsedRole) || !Enum.IsDefined(parsedRole))
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, $"Vai trò '{row.RoleCode}' không hợp lệ."));
                continue;
            }
            if (row.ValidFrom.HasValue && row.ValidTo.HasValue && row.ValidTo.Value < row.ValidFrom.Value)
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Ngày kết thúc hiệu lực vai trò phải sau hoặc bằng ngày bắt đầu."));
                continue;
            }
            if (!string.IsNullOrWhiteSpace(row.InitialPassword) && row.InitialPassword.Trim().Length < 8)
            {
                errors.Add(new BulkImportErrorItem(row.RowNumber, code, "Mật khẩu ban đầu phải có ít nhất 8 ký tự."));
                continue;
            }

            var pwd = string.IsNullOrWhiteSpace(row.InitialPassword) ? GenerateTemporaryPassword() : row.InitialPassword.Trim();
            var user = new User
            {
                EmployeeCode = code,
                FullName = row.FullName.Trim(),
                Email = email,
                UnitId = unit.Id,
                IsActive = true,
                MustChangePassword = true
            };
            user.PasswordHash = hasher.HashPassword(user, pwd);
            user.UserRoles.Add(new UserRole
            {
                UserId = user.Id,
                RoleCode = parsedRole,
                ValidFrom = row.ValidFrom,
                ValidTo = row.ValidTo
            });

            db.Add(user);
            audit.StageLog("User", user.Id, "ADMIN_BULK_IMPORT_USER", actorId,
                after: new { user.EmployeeCode, user.FullName, UnitCode = unit.Code, Role = parsedRole.ToString() });

            existingCodes.Add(code);
            existingEmails.Add(email);
            created.Add(new CreatedCredentialPreview(code, user.FullName, pwd));
        }

        if (created.Count > 0)
            await db.SaveChangesAsync(ct);

        return new BulkImportUsersResult(rows.Count, created.Count, errors.Count, errors, created);
    }

    public byte[] GetImportTemplate() => excelImport.GenerateImportTemplate();

    private static void ValidateRoleAssignments(List<RoleAssignmentInput> roles)
    {
        foreach (var r in roles)
        {
            if (r.ValidFrom.HasValue && r.ValidTo.HasValue && r.ValidTo.Value < r.ValidFrom.Value)
                throw new DomainException("BR_17_INVALID_ROLE_PERIOD", "Ngày kết thúc hiệu lực vai trò phải sau ngày bắt đầu.", 400);
        }
    }

    private static string GenerateTemporaryPassword()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
        var bytes = RandomNumberGenerator.GetBytes(8);
        var body = new string(bytes.Select(b => chars[b % chars.Length]).ToArray());
        return $"Ntu@{body}";
    }

    private static AdminUserDto MapUser(User u, DateTimeOffset now) =>
        new(
            u.Id,
            u.EmployeeCode,
            u.FullName,
            u.Email,
            u.UnitId,
            u.Unit.Code,
            u.Unit.Name,
            u.IsActive,
            u.MustChangePassword,
            u.LastLoginAt,
            u.CreatedAt,
            u.UserRoles.Select(r => new UserRoleDto(
                r.Id, r.RoleCode.ToString(), r.ValidFrom, r.ValidTo, r.IsCurrentlyValid(now))).ToList());

    private static bool IsAscii(string value) => value.All(c => c < 128);
}
