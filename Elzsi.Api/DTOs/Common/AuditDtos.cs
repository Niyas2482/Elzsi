namespace Elzsi.Api.DTOs.Common;

public class AuditLogQuery : PagedQuery
{
    public string? EntityType { get; set; }
    public long? EntityId { get; set; }
    public long? UserId { get; set; }
    public string? Action { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class AuditLogDto
{
    public long Id { get; set; }
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public long? EntityId { get; set; }
    public string? UserName { get; set; }
    public long? UserId { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime OccurredAt { get; set; }

}