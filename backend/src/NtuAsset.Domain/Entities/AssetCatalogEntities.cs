using System.Text.Json;
using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

public class AssetCategory : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AssetClass AssetClass { get; set; } = AssetClass.TANGIBLE;

    /// <summary>Đánh dấu nhóm Nhà làm việc / Công trình sự nghiệp để xét ngưỡng 500 triệu Bộ GD&ĐT (BR-06 - Điều 28.3.a).</summary>
    public bool IsBuildingOrFacility { get; set; }
    public decimal DefaultDepreciationRate { get; set; }
    public int DefaultUsefulLifeMonths { get; set; }
    public JsonDocument SpecSchemaJson { get; set; } = JsonDocument.Parse("{}");

    public ICollection<AssetModel> Models { get; set; } = [];
    public ICollection<QuotaStandard> QuotaStandards { get; set; } = [];
}

/// <summary>
/// Tiêu chuẩn, định mức sử dụng tài sản công (Điều 5 QĐ 686 - 4 nhóm định mức).
/// </summary>
public class QuotaStandard : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public QuotaCategory QuotaCategory { get; set; } = QuotaCategory.GENERAL_EQUIPMENT;
    public Guid AssetCategoryId { get; set; }
    public int MaxQuantityPerUnit { get; set; }
    public decimal MaxUnitPrice { get; set; }
    public WorkflowStatus ApprovalStatus { get; set; } = WorkflowStatus.APPROVED;

    public AssetCategory AssetCategory { get; set; } = null!;
}

public class AssetModel : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public Guid CategoryId { get; set; }
    public string Manufacturer { get; set; } = string.Empty;

    /// <summary>Chu kỳ bảo dưỡng khuyến cáo NSX / hạn kiểm định PCCC (Điều 15.2.d, Điều 14.1).</summary>
    public int? MaintenanceIntervalDays { get; set; }
    public JsonDocument DefaultSpecsJson { get; set; } = JsonDocument.Parse("{}");

    public AssetCategory Category { get; set; } = null!;
    public ICollection<Asset> Assets { get; set; } = [];
}
