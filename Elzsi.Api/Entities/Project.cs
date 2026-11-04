namespace Elzsi.Api.Entities;

public enum ProjectStatus : byte
{
    Planning = 0,
    InProgress = 1,
    OnHold = 2,
    Completed = 3,
    Delayed = 4
}

public class Project
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";

    public long ClientId { get; set; }
    public Client Client { get; set; } = null!;

    public string SiteAddress { get; set; } = "";
    public string City { get; set; } = "";
    public string Category { get; set; } = "";

    public long ManagerId { get; set; }
    public User Manager { get; set; } = null!;

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal ApprovedBudget { get; set; }          // decimal, never double
    public ProjectStatus Status { get; set; } = ProjectStatus.Planning;
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();   // stops two people overwriting each other

    public List<ProjectMember> Members { get; set; } = new();
}