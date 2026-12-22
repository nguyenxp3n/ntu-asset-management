using NtuAsset.Domain.Common;

namespace NtuAsset.Domain.Entities;

public class RefreshToken : BaseEntity
{
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; set; }
    public bool IsRevoked { get; set; }

    public User User { get; set; } = null!;

    public bool IsValid(DateTimeOffset now) => !IsRevoked && ExpiresAt > now;
}
