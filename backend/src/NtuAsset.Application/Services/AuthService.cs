using Microsoft.EntityFrameworkCore;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Entities;

namespace NtuAsset.Application.Services;

public class AuthService(
    IAppDbContext db,
    IPasswordHasherService hasher,
    IJwtTokenService jwt,
    IAuditLogService audit)
{
    public async Task<LoginResponse> LoginAsync(LoginRequest request, CancellationToken ct = default)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Identifier) || string.IsNullOrWhiteSpace(request.Password))
            throw new DomainException("AUTH_INVALID_INPUT", "Vui lòng nhập Mã cán bộ/Email và mật khẩu.", 400);
        var identifierRaw = request.Identifier.Trim();

        User? user;
        if (IsAscii(identifierRaw))
        {
            var identifier = identifierRaw.ToLowerInvariant();
            user = await db.Users
                .Include(u => u.Unit)
                .Include(u => u.UserRoles)
                .FirstOrDefaultAsync(
                    u => u.EmployeeCode.ToLower() == identifier || u.Email.ToLower() == identifier, ct);
        }
        else
        {
            var minLen = Math.Min(identifierRaw.Length, Math.Min(identifierRaw.ToUpperInvariant().Length, identifierRaw.ToLowerInvariant().Length));
            var maxLen = Math.Max(identifierRaw.Length, Math.Max(identifierRaw.ToUpperInvariant().Length, identifierRaw.ToLowerInvariant().Length));
            var candidates = await db.Users
                .Include(u => u.Unit)
                .Include(u => u.UserRoles)
                .Where(u => (u.EmployeeCode.Length >= minLen && u.EmployeeCode.Length <= maxLen) ||
                            (u.Email.Length >= minLen && u.Email.Length <= maxLen))
                .ToListAsync(ct);

            user = candidates.FirstOrDefault(u =>
                string.Equals(u.EmployeeCode, identifierRaw, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(u.Email, identifierRaw, StringComparison.OrdinalIgnoreCase));
        }

        if (user is null || !hasher.VerifyPassword(user, request.Password))
            throw new DomainException("AUTH_INVALID_CREDENTIALS", "Mã cán bộ/Email hoặc mật khẩu không chính xác.", 401);

        if (!user.IsActive)
            throw new DomainException("AUTH_ACCOUNT_LOCKED", "Tài khoản đã bị khóa. Vui lòng liên hệ Phòng HT&CNTT.", 403);

        var now = DateTimeOffset.UtcNow;
        var activeRoles = user.UserRoles
            .Where(r => r.IsCurrentlyValid(now))
            .Select(r => r.RoleCode)
            .Distinct()
            .ToList();

        if (activeRoles.Count == 0)
            throw new DomainException("AUTH_NO_ACTIVE_ROLE", "Tài khoản hiện không có vai trò nào còn hiệu lực (hết hạn đợt kiểm tra hoặc chưa gán quyền).", 403);

        var profile = await BuildProfileAsync(user, activeRoles, now, ct);

        if (user.MustChangePassword)
        {
            var tempToken = jwt.GenerateAccessToken(user, activeRoles, isPasswordChangeOnly: true);
            return new LoginResponse(tempToken, null, RequirePasswordChange: true, profile);
        }

        return await IssueSessionAsync(user, activeRoles, profile, now, ct);
    }

    /// <summary>
    /// Đăng nhập qua SSO/OIDC (Cổng cán bộ NTU): chỉ chấp nhận tài khoản đã được Phòng HT&CNTT cấp trong bảng users (không tự đăng ký).
    /// </summary>
    public async Task<LoginResponse> LoginWithSsoIdentityAsync(
        string? employeeCode,
        string? email,
        string provider,
        string allowedEmailDomain,
        CancellationToken ct = default)
    {
        var codeRaw = employeeCode?.Trim();
        var emailRaw = email?.Trim();

        if (string.IsNullOrWhiteSpace(codeRaw) && string.IsNullOrWhiteSpace(emailRaw))
            throw new DomainException("SSO_MISSING_IDENTITY", "Token SSO không chứa mã cán bộ hoặc email hợp lệ.", 401);

        if (!string.IsNullOrWhiteSpace(emailRaw) && !string.IsNullOrWhiteSpace(allowedEmailDomain))
        {
            var normalizedDomain = allowedEmailDomain.Trim();
            if (!normalizedDomain.StartsWith('@'))
                normalizedDomain = "@" + normalizedDomain;
            if (!emailRaw.EndsWith(normalizedDomain, StringComparison.OrdinalIgnoreCase))
                throw new DomainException("SSO_DOMAIN_NOT_ALLOWED", $"Chỉ chấp nhận tài khoản email thuộc tên miền {normalizedDomain}.", 403);
        }

        User? user;
        if ((string.IsNullOrWhiteSpace(codeRaw) || IsAscii(codeRaw)) &&
            (string.IsNullOrWhiteSpace(emailRaw) || IsAscii(emailRaw)))
        {
            var codeNorm = codeRaw?.ToLowerInvariant();
            var emailNorm = emailRaw?.ToLowerInvariant();
            user = await db.Users
                .Include(u => u.Unit)
                .Include(u => u.UserRoles)
                .FirstOrDefaultAsync(u =>
                    (!string.IsNullOrWhiteSpace(codeNorm) && u.EmployeeCode.ToLower() == codeNorm) ||
                    (!string.IsNullOrWhiteSpace(emailNorm) && u.Email.ToLower() == emailNorm), ct);
        }
        else
        {
            var codeLen = codeRaw?.Length ?? -1;
            var emailLen = emailRaw?.Length ?? -1;
            var candidates = await db.Users
                .Include(u => u.Unit)
                .Include(u => u.UserRoles)
                .Where(u =>
                    (codeLen > 0 && u.EmployeeCode.Length == codeLen) ||
                    (emailLen > 0 && u.Email.Length == emailLen))
                .ToListAsync(ct);

            user = candidates.FirstOrDefault(u =>
                (!string.IsNullOrWhiteSpace(codeRaw) && string.Equals(u.EmployeeCode, codeRaw, StringComparison.OrdinalIgnoreCase)) ||
                (!string.IsNullOrWhiteSpace(emailRaw) && string.Equals(u.Email, emailRaw, StringComparison.OrdinalIgnoreCase)));
        }

        if (user is null)
            throw new DomainException("SSO_USER_NOT_PROVISIONED",
                "Tài khoản chưa được Phòng HT&CNTT cấp quyền trong Hệ thống Quản lý Tài sản. Không hỗ trợ tự đăng ký.", 403);

        if (!user.IsActive)
            throw new DomainException("AUTH_ACCOUNT_LOCKED", "Tài khoản đã bị khóa. Vui lòng liên hệ Phòng HT&CNTT.", 403);

        var now = DateTimeOffset.UtcNow;
        var activeRoles = user.UserRoles
            .Where(r => r.IsCurrentlyValid(now))
            .Select(r => r.RoleCode)
            .Distinct()
            .ToList();

        if (activeRoles.Count == 0)
            throw new DomainException("AUTH_NO_ACTIVE_ROLE", "Tài khoản hiện không có vai trò nào còn hiệu lực.", 403);

        audit.StageLog("User", user.Id, "SSO_LOGIN_SUCCESS", user.Id,
            after: new { Provider = provider, user.EmployeeCode, user.Email });

        var profile = await BuildProfileAsync(user, activeRoles, now, ct);
        return await IssueSessionAsync(user, activeRoles, profile, now, ct);
    }

    private async Task<LoginResponse> IssueSessionAsync(
        User user, List<Domain.Enums.SystemRole> activeRoles, UserProfileDto profile, DateTimeOffset now, CancellationToken ct)
    {
        var accessToken = jwt.GenerateAccessToken(user, activeRoles, isPasswordChangeOnly: false);
        var (plainRefresh, tokenHash, expiresAt) = jwt.GenerateRefreshToken();

        user.LastLoginAt = now;
        db.Add(new RefreshToken
        {
            UserId = user.Id,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt
        });
        await db.SaveChangesAsync(ct);

        return new LoginResponse(accessToken, plainRefresh, RequirePasswordChange: false, profile);
    }

    public async Task<LoginResponse> RefreshTokenAsync(RefreshTokenRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            throw new DomainException("AUTH_INVALID_REFRESH", "Refresh token không hợp lệ.", 401);

        var hash = jwt.HashToken(request.RefreshToken);
        var now = DateTimeOffset.UtcNow;

        var existing = await db.RefreshTokens
            .Include(t => t.User).ThenInclude(u => u.Unit)
            .Include(t => t.User).ThenInclude(u => u.UserRoles)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);

        if (existing is null)
            throw new DomainException("AUTH_INVALID_REFRESH", "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.", 401);

        if (existing.IsRevoked)
        {
            var activeUserTokens = await db.RefreshTokens
                .Where(t => t.UserId == existing.UserId && !t.IsRevoked)
                .ToListAsync(ct);
            foreach (var t in activeUserTokens) t.IsRevoked = true;
            audit.StageLog("User", existing.UserId, "REFRESH_TOKEN_REUSE_DETECTED", existing.UserId,
                after: new { RevokedTokenCount = activeUserTokens.Count });
            await db.SaveChangesAsync(ct);
            throw new DomainException("AUTH_REFRESH_REUSED", "Phát hiện sử dụng lại refresh token đã thu hồi. Toàn bộ phiên đã bị đăng xuất.", 401);
        }

        if (!existing.IsValid(now) || !existing.User.IsActive)
            throw new DomainException("AUTH_INVALID_REFRESH", "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.", 401);

        var activeRoles = existing.User.UserRoles
            .Where(r => r.IsCurrentlyValid(now))
            .Select(r => r.RoleCode)
            .Distinct()
            .ToList();

        if (activeRoles.Count == 0)
            throw new DomainException("AUTH_NO_ACTIVE_ROLE", "Quyền truy cập của tài khoản đã hết hiệu lực.", 403);

        existing.IsRevoked = true;
        var accessToken = jwt.GenerateAccessToken(existing.User, activeRoles);
        var (plainRefresh, tokenHash, expiresAt) = jwt.GenerateRefreshToken();
        db.Add(new RefreshToken
        {
            UserId = existing.UserId,
            TokenHash = tokenHash,
            ExpiresAt = expiresAt
        });
        await db.SaveChangesAsync(ct);

        var profile = await BuildProfileAsync(existing.User, activeRoles, now, ct);
        return new LoginResponse(accessToken, plainRefresh, RequirePasswordChange: false, profile);
    }

    public async Task<LoginResponse> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 8)
            throw new DomainException("AUTH_WEAK_PASSWORD", "Mật khẩu mới phải có ít nhất 8 ký tự.", 400);

        var user = await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy người dùng.", 404);

        if (!hasher.VerifyPassword(user, request.CurrentPassword))
            throw new DomainException("AUTH_WRONG_CURRENT_PASSWORD", "Mật khẩu hiện tại không chính xác.", 400);

        if (request.CurrentPassword == request.NewPassword)
            throw new DomainException("AUTH_SAME_PASSWORD", "Mật khẩu mới không được trùng mật khẩu hiện tại.", 400);

        var now = DateTimeOffset.UtcNow;
        var activeRoles = user.UserRoles
            .Where(r => r.IsCurrentlyValid(now))
            .Select(r => r.RoleCode)
            .Distinct()
            .ToList();

        if (activeRoles.Count == 0)
            throw new DomainException("AUTH_NO_ACTIVE_ROLE", "Tài khoản hiện không có vai trò nào còn hiệu lực.", 403);

        var wasMustChangePassword = user.MustChangePassword;
        var (plainRefresh, tokenHash, expiresAt) = jwt.GenerateRefreshToken();

        await db.ExecuteInTransactionAsync(async token =>
        {
            user.PasswordHash = hasher.HashPassword(user, request.NewPassword);
            user.MustChangePassword = false;
            user.LastLoginAt = now;
            user.UpdatedAt = now;

            // Thu hồi toàn bộ refresh token cũ khi đổi mật khẩu
            var oldTokens = await db.RefreshTokens
                .Where(t => t.UserId == user.Id && !t.IsRevoked)
                .ToListAsync(token);
            foreach (var t in oldTokens) t.IsRevoked = true;

            db.Add(new RefreshToken
            {
                UserId = user.Id,
                TokenHash = tokenHash,
                ExpiresAt = expiresAt
            });

            audit.StageLog("User", user.Id, "CHANGE_PASSWORD", user.Id,
                before: new { MustChangePassword = wasMustChangePassword },
                after: new { MustChangePassword = false });

            await db.SaveChangesAsync(token);
        }, ct);

        var accessToken = jwt.GenerateAccessToken(user, activeRoles);
        var profile = await BuildProfileAsync(user, activeRoles, now, ct);
        return new LoginResponse(accessToken, plainRefresh, RequirePasswordChange: false, profile);
    }

    public async Task<UserProfileDto> GetProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await db.Users
            .Include(u => u.Unit)
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.Id == userId, ct)
            ?? throw new DomainException("USER_NOT_FOUND", "Không tìm thấy tài khoản.", 404);

        var now = DateTimeOffset.UtcNow;
        var activeRoles = user.UserRoles
            .Where(r => r.IsCurrentlyValid(now))
            .Select(r => r.RoleCode)
            .Distinct()
            .ToList();

        return await BuildProfileAsync(user, activeRoles, now, ct);
    }

    public async Task LogoutAsync(Guid userId, string? refreshToken, CancellationToken ct = default)
    {
        if (!string.IsNullOrWhiteSpace(refreshToken))
        {
            var hash = jwt.HashToken(refreshToken);
            var token = await db.RefreshTokens.FirstOrDefaultAsync(t => t.UserId == userId && t.TokenHash == hash, ct);
            if (token is not null)
            {
                token.IsRevoked = true;
                await db.SaveChangesAsync(ct);
            }
        }
    }

    private async Task<UserProfileDto> BuildProfileAsync(
        User user, List<Domain.Enums.SystemRole> activeRoles, DateTimeOffset now, CancellationToken ct)
    {
        var delegations = await db.ApproverDelegations
            .Include(d => d.Delegator)
            .Where(d => d.DelegateId == user.Id && !d.IsRevoked && d.ValidFrom <= now && d.ValidTo >= now)
            .Select(d => new ActiveDelegationDto(
                d.Id, d.DelegatorId, d.Delegator.FullName, d.Scope, d.DecisionRefNo, d.ValidFrom, d.ValidTo))
            .ToListAsync(ct);

        return new UserProfileDto(
            user.Id,
            user.EmployeeCode,
            user.FullName,
            user.Email,
            user.UnitId,
            user.Unit.Code,
            user.Unit.Name,
            user.Unit.IsIndependentAccounting,
            user.MustChangePassword,
            activeRoles.Select(r => r.ToString()).ToList(),
            delegations);
    }

    private static bool IsAscii(string value) => value.All(c => c < 128);
}
