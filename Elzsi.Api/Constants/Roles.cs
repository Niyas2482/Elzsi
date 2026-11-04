namespace Elzsi.Api.Constants;

public static class Roles
{
    public const string Admin = "Admin";
    public const string Manager = "Manager";
    public const string ProjectManager = "Project Manager";
    public const string SiteManager = "Site Manager";
    public const string SiteEngineer = "Site Engineer";
    public const string Accountant = "Accountant";
    public const string ProcurementManager = "Procurement Manager";
    public const string Storekeeper = "Storekeeper";
    public const string Viewer = "Viewer";

    public static readonly string[] All =
    {
        Admin, Manager, ProjectManager, SiteManager, SiteEngineer,
        Accountant, ProcurementManager, Storekeeper, Viewer
    };
}