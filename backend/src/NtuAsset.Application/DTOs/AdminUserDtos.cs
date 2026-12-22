using NtuAsset.Domain.Enums;

namespace NtuAsset.Application.DTOs;

public sealed record RoleAssignmentInput(
    SystemRole RoleCode,
    DateTimeOffset? ValidFrom = null,
    DateTimeOffset? ValidTo = null);

public sealed record CreateUserRequest(
    string EmployeeCode,
    string FullName,
    string Email,
    Guid UnitId,
    string? InitialPassword,
    bool MustChangePassword,
    List<RoleAssignmentInput> Roles);

public sealed record UpdateUserRequest(
    string FullName,
    string Email,
    Guid UnitId,
    List<RoleAssignmentInput> Roles);

public sealed record ResetPasswordRequest(string? NewPassword, bool MustChangePassword = true);

public sealed record ToggleUserStatusRequest(bool IsActive);

public sealed record UserRoleDto(
    Guid Id,
    string RoleCode,
    DateTimeOffset? ValidFrom,
    DateTimeOffset? ValidTo,
    bool IsCurrentlyValid);

public sealed record AdminUserDto(
    Guid Id,
    string EmployeeCode,
    string FullName,
    string Email,
    Guid UnitId,
    string UnitCode,
    string UnitName,
    bool IsActive,
    bool MustChangePassword,
    DateTimeOffset? LastLoginAt,
    DateTimeOffset CreatedAt,
    List<UserRoleDto> Roles);

public sealed record CreateUserResult(AdminUserDto User, string PlainInitialPassword);

public sealed record ResetPasswordResult(Guid UserId, string EmployeeCode, string PlainNewPassword);

public sealed record BulkImportUsersResult(
    int TotalRows,
    int CreatedCount,
    int FailedCount,
    List<BulkImportErrorItem> Errors,
    List<CreatedCredentialPreview> CreatedCredentials);

public sealed record BulkImportErrorItem(int RowNumber, string EmployeeCode, string Error);

public sealed record CreatedCredentialPreview(string EmployeeCode, string FullName, string TemporaryPassword);
