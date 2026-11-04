namespace Elzsi.Api.Entities;

public class AuditLog
{
    public long Id { get; set; }
    public long? OrganizationId { get; set; }
    public long? UserId { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public DateTime TimestampUtc { get; set; } = DateTime.UtcNow;
    public string? IpAddress { get; set; }
}