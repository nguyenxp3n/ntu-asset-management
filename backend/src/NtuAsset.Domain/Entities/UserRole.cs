using NtuAsset.Domain.Common;
using NtuAsset.Domain.Enums;

namespace NtuAsset.Domain.Entities;

public class UserRole : BaseEntity
{
    public Guid UserId { get; set; }
    public SystemRole RoleCode { get; set; }

    /// <summary>BR-17: Hỗ trợ gán quyền AUDITOR (Tổ kiểm tra nội bộ) theo thời hạn đợt kiểm tra.</summary>
    public DateTimeOffset? ValidFrom { get; set; }
    public DateTimeOffset? ValidTo { get; set; }

    public User User { get; set; } = null!;

    public bool IsCurrentlyValid(DateTimeOffset now)
    {
        if (ValidFrom.HasValue && now < ValidFrom.Value) return false;
        if (ValidTo.HasValue && now > ValidTo.Value) return false;
        return true;
    }
}
