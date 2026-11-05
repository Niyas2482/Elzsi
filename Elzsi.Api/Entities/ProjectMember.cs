namespace Elzsi.Api.Entities;

public class ProjectMember
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long UserId { get; set; }
    public User User { get; set; } = null!;

    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
    public bool IsActive { get; set; } = true;
}