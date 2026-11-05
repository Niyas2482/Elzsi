using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Projects;

public abstract class ProjectBaseDto
{
    public string ProjectName { get; set; } = "";
    public long ClientId { get; set; }
    public string SiteAddress { get; set; } = "";
    public string City { get; set; } = "";
    public string Category { get; set; } = "";
    public long ManagerId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal ApprovedBudget { get; set; }
    public string? Description { get; set; }
}

public class CreateProjectDto : ProjectBaseDto
{
    public string ProjectCode { get; set; } = "";
}

public class UpdateProjectDto : ProjectBaseDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ChangeStatusDto
{
    public ProjectStatus Status { get; set; }
}

public class AddProjectMemberDto
{
    public long UserId { get; set; }
}

public class ProjectDto
{
    public long Id { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public long ClientId { get; set; }
    public string ClientName { get; set; } = "";
    public string SiteAddress { get; set; } = "";
    public string City { get; set; } = "";
    public string Category { get; set; } = "";
    public long ManagerId { get; set; }
    public string ManagerName { get; set; } = "";
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal ApprovedBudget { get; set; }
    public ProjectStatus Status { get; set; }
    public string? Description { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ProjectMemberDto
{
    public long UserId { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public bool IsManager { get; set; }
    public DateTime AssignedAt { get; set; }
}

public class ProjectListQuery : PagedQuery
{
    public ProjectStatus? Status { get; set; }
    public long? ClientId { get; set; }
}