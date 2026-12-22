using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NtuAsset.Application.Interfaces;
using NtuAsset.Domain.Entities;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Infrastructure.Security;

public class JwtOptions
{
    public const string SectionName = "Jwt";
    public string SecretKey { get; set; } = string.Empty;
    public string Issuer { get; set; } = "NtuAssetManagement";
    public string Audience { get; set; } = "NtuAssetClients";
    public int AccessTokenMinutes { get; set; } = 60;
    public int RefreshTokenDays { get; set; } = 7;
}

public class PasswordHasherService : IPasswordHasherService
{
    private readonly PasswordHasher<User> _hasher = new();

    public string HashPassword(User user, string plainPassword) =>
        _hasher.HashPassword(user, plainPassword);

    public bool VerifyPassword(User user, string plainPassword) =>
        _hasher.VerifyHashedPassword(user, user.PasswordHash, plainPassword) != PasswordVerificationResult.Failed;
}

public class JwtTokenService(IOptions<JwtOptions> options) : IJwtTokenService
{
    private readonly JwtOptions _opt = options.Value;

    public string GenerateAccessToken(User user, IEnumerable<SystemRole> activeRoles, bool isPasswordChangeOnly = false)
    {
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("employee_code", user.EmployeeCode),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new("unit_id", user.UnitId.ToString()),
            new("pwd_change_only", isPasswordChangeOnly ? "true" : "false")
        };

        if (!isPasswordChangeOnly)
        {
            foreach (var role in activeRoles)
                claims.Add(new Claim(ClaimTypes.Role, role.ToString()));
        }

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_opt.SecretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var expires = isPasswordChangeOnly
            ? DateTime.UtcNow.AddMinutes(15)
            : DateTime.UtcNow.AddMinutes(_opt.AccessTokenMinutes);

        var token = new JwtSecurityToken(
            issuer: _opt.Issuer,
            audience: _opt.Audience,
            claims: claims,
            expires: expires,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public (string PlainToken, string TokenHash, DateTimeOffset ExpiresAt) GenerateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(48);
        var plain = Convert.ToBase64String(bytes);
        var hash = HashToken(plain);
        var expiresAt = DateTimeOffset.UtcNow.AddDays(_opt.RefreshTokenDays);
        return (plain, hash, expiresAt);
    }

    public string HashToken(string plainToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(plainToken));
        return Convert.ToHexString(bytes);
    }
}

public class AuditLogService(IAppDbContext db) : IAuditLogService
{
    private static readonly JsonSerializerOptions JsonOpts = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public void StageLog(
        string entityName,
        Guid entityId,
        string action,
        Guid actorId,
        object? before = null,
        object? after = null,
        Guid? actedAsDelegateForId = null,
        string? documentRefNo = null)
    {
        var log = new AuditLog
        {
            EntityName = entityName,
            EntityId = entityId,
            Action = action,
            ActorId = actorId,
            ActedAsDelegateForId = actedAsDelegateForId,
            DocumentRefNo = documentRefNo,
            BeforeJson = before is null ? null : JsonDocument.Parse(JsonSerializer.Serialize(before, JsonOpts)),
            AfterJson = after is null ? null : JsonDocument.Parse(JsonSerializer.Serialize(after, JsonOpts)),
            OccurredAt = DateTimeOffset.UtcNow
        };
        db.Add(log);
    }
}
