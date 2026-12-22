using System.Text.Json;
using NtuAsset.Domain.Common;

namespace NtuAsset.Domain.Entities;

public class Notification : BaseEntity
{
    public Guid RecipientUserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Category { get; set; } = "SYSTEM";
    public bool IsRead { get; set; }

    public User RecipientUser { get; set; } = null!;
}

/// <summary>
/// Bảng cấu hình dạng Key-Value JSONB (khắc phục lỗi bảng settings 160+ cột của Snipe-IT).
/// </summary>
public class SystemSetting : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string GroupName { get; set; } = "GENERAL";
    public JsonDocument ValueJson { get; set; } = JsonDocument.Parse("{}");
    public string? Description { get; set; }
}
