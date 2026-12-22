using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using NtuAsset.Api.Security;
using NtuAsset.Application.DTOs;
using NtuAsset.Application.Services;

namespace NtuAsset.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController(AuthService authService, IConfiguration config, IHostEnvironment env) : ControllerBase
{
    private static readonly ConcurrentDictionary<string, ConfigurationManager<OpenIdConnectConfiguration>> OidcConfigManagers =
        new(StringComparer.OrdinalIgnoreCase);
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request, CancellationToken ct)
        => Ok(await authService.LoginAsync(request, ct));

    [HttpGet("sso/config")]
    [AllowAnonymous]
    public ActionResult<SsoConfigDto> GetSsoConfig()
    {
        var enabled = config.GetValue<bool>("Sso:Enabled");
        var providerName = config["Sso:ProviderName"] ?? "Cổng cán bộ NTU";
        var authorizeUrl = config["Sso:AuthorizeUrl"];
        var allowedDomain = config["Sso:AllowedEmailDomain"] ?? "@ntu.edu.vn";
        return Ok(new SsoConfigDto(enabled, providerName, string.IsNullOrWhiteSpace(authorizeUrl) ? null : authorizeUrl, allowedDomain));
    }

    [HttpPost("sso/callback")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<ActionResult<LoginResponse>> SsoCallback([FromBody] SsoCallbackRequest request, CancellationToken ct)
    {
        var enabled = config.GetValue<bool>("Sso:Enabled");
        var authority = config["Sso:Authority"]?.TrimEnd('/');
        var clientId = config["Sso:ClientId"]?.Trim();
        var allowedDomain = config["Sso:AllowedEmailDomain"] ?? "@ntu.edu.vn";
        var providerName = request.Provider ?? config["Sso:ProviderName"] ?? "NTU_SSO";

        if (!enabled || string.IsNullOrWhiteSpace(authority) || string.IsNullOrWhiteSpace(clientId))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                errorCode = "SSO_NOT_CONFIGURED",
                detail = "Đăng nhập SSO chưa được Phòng HT&CNTT cấu hình (Sso:Enabled, Authority, ClientId). Vui lòng đăng nhập bằng Mã cán bộ và mật khẩu."
            });
        }

        if (string.IsNullOrWhiteSpace(request.IdToken))
            return BadRequest(new { errorCode = "SSO_EMPTY_TOKEN", detail = "Thiếu ID Token từ nhà cung cấp SSO." });

        var requireHttps = !env.IsDevelopment()
            || authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
        if (requireHttps && !authority.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                errorCode = "SSO_INSECURE_AUTHORITY",
                detail = "Sso:Authority phải sử dụng HTTPS ngoài môi trường Development."
            });
        }

        var metadataUrl = $"{authority}/.well-known/openid-configuration";
        var configManager = OidcConfigManagers.GetOrAdd(
            metadataUrl,
            url => new ConfigurationManager<OpenIdConnectConfiguration>(
                url,
                new OpenIdConnectConfigurationRetriever(),
                new HttpDocumentRetriever { RequireHttps = requireHttps }));

        OpenIdConnectConfiguration oidcConfig;
        try
        {
            oidcConfig = await configManager.GetConfigurationAsync(ct);
        }
        catch (Exception)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new
            {
                errorCode = "SSO_METADATA_UNAVAILABLE",
                detail = "Không thể kết nối máy chủ cấu hình SSO/OIDC."
            });
        }
        var validationParams = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = oidcConfig.Issuer,
            ValidateAudience = true,
            ValidAudience = clientId,
            ValidateLifetime = true,
            IssuerSigningKeys = oidcConfig.SigningKeys,
            ValidateIssuerSigningKey = true,
            ClockSkew = TimeSpan.FromMinutes(2)
        };

        ClaimsPrincipal principal;
        try
        {
            principal = new JwtSecurityTokenHandler().ValidateToken(request.IdToken, validationParams, out _);
        }
        catch (SecurityTokenException)
        {
            return Unauthorized(new { errorCode = "SSO_INVALID_TOKEN", detail = "ID Token SSO không hợp lệ hoặc đã hết hạn." });
        }

        var employeeCode = principal.FindFirst("employee_code")?.Value
                           ?? principal.FindFirst("preferred_username")?.Value;
        var email = principal.FindFirst(ClaimTypes.Email)?.Value
                    ?? principal.FindFirst("email")?.Value;

        var loginResp = await authService.LoginWithSsoIdentityAsync(employeeCode, email, providerName, allowedDomain, ct);
        return Ok(loginResp);
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting("AuthStrict")]
    public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshTokenRequest request, CancellationToken ct)
        => Ok(await authService.RefreshTokenAsync(request, ct));

    [HttpPost("change-password")]
    [Authorize]
    public async Task<ActionResult<LoginResponse>> ChangePassword([FromBody] ChangePasswordRequest request, CancellationToken ct)
        => Ok(await authService.ChangePasswordAsync(User.GetUserId(), request, ct));

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<UserProfileDto>> Me(CancellationToken ct)
        => Ok(await authService.GetProfileAsync(User.GetUserId(), ct));

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] RefreshTokenRequest? request,
        CancellationToken ct)
    {
        await authService.LogoutAsync(User.GetUserId(), request?.RefreshToken, ct);
        return NoContent();
    }
}
