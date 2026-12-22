namespace NtuAsset.Application.DTOs;

public sealed record LoginRequest(string Identifier, string Password);

public sealed record RefreshTokenRequest(string? RefreshToken);

public sealed record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public sealed record SsoConfigDto(
    bool Enabled,
    string ProviderName,
    string? AuthorizeUrl,
    string AllowedEmailDomain);

public sealed record SsoCallbackRequest(string IdToken, string? Provider = null);

public sealed record LoginResponse(
    string AccessToken,
    string? RefreshToken,
    bool RequirePasswordChange,
    UserProfileDto User);

public sealed record ActiveDelegationDto(
    Guid Id,
    Guid DelegatorId,
    string DelegatorName,
    string Scope,
    string? DecisionRefNo,
    DateTimeOffset ValidFrom,
    DateTimeOffset ValidTo);

public sealed record UserProfileDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Email,
    Guid UnitId,
    string UnitCode,
    string UnitName,
    bool IsIndependentAccounting,
    bool MustChangePassword,
    List<string> ActiveRoles,
    List<ActiveDelegationDto> ActiveDelegations);
