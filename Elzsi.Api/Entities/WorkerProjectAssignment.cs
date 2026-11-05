namespace Elzsi.Api.Entities;

public class WorkerProjectAssignment
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long WorkerId { get; set; }
    public Worker Worker { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public DateOnly FromDate { get; set; }
    public DateOnly? ToDate { get; set; }          // empty means "still on this project"

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
}