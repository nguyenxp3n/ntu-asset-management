using System.Text.Json;

namespace NtuAsset.Domain.Entities;

/// <summary>
/// BR-14 (Điều 4.6-7 QĐ 686): Audit Trail bất biến (append-only), ghi tường minh trong DB Transaction.
/// </summary>
public class AuditLog
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string EntityName { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string Action { get; set; } = string.Empty;
    public Guid ActorId { get; set; }
    public Guid? ActedAsDelegateForId { get; set; }
    public string? DocumentRefNo { get; set; }
    public JsonDocument? BeforeJson { get; set; }
    public JsonDocument? AfterJson { get; set; }
    public DateTimeOffset OccurredAt { get; set; } = DateTimeOffset.UtcNow;

    public User Actor { get; set; } = null!;
}
