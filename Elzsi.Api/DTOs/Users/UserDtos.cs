using Elzsi.Api.DTOs.Common;

namespace Elzsi.Api.DTOs.Users;

public class CreateUserDto
{
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string Password { get; set; } = "";
    public List<string> Roles { get; set; } = new();
}

public class UserDto
{
    public long Id { get; set; }
    public string Email { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public bool IsActive { get; set; }
    public List<string> Roles { get; set; } = new();
    public DateTime? LastLoginAt { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class UserListQuery : PagedQuery
{
    public string? Role { get; set; }
    public bool? IsActive { get; set; }
}