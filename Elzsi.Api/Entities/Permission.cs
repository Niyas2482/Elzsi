namespace Elzsi.Api.Entities;

public class Permission
{
    public long Id { get; set; }
    public string Code { get; set; } = "";     // example: projects.read
    public string Module { get; set; } = "";
    public string? Description { get; set; }

    public List<RolePermission> RolePermissions { get; set; } = new();
}