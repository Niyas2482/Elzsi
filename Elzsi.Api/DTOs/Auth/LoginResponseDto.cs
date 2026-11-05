namespace Elzsi.Api.DTOs.Auth;

public class LoginResponseDto
{
    public string AccessToken { get; set; } = "";
    public DateTime ExpiresAtUtc { get; set; }
    public UserInfoDto User { get; set; } = new();
    public List<string> Roles { get; set; } = new();
    public List<string> Permissions { get; set; } = new();       // for hiding buttons only
    public List<AssignedProjectDto>? AssignedProjects { get; set; }   // manager login only
}

public class UserInfoDto
{
    public long Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public long OrganizationId { get; set; }
    public string OrganizationName { get; set; } = "";
}

public class AssignedProjectDto
{
    public long Id { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
}