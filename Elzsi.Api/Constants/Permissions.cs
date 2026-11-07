
namespace Elzsi.Api.Constants;

public static class Permissions
{
    public const string UsersRead = "users.read";
    public const string UsersManage = "users.manage";
    public const string RolesManage = "roles.manage";
    public const string OrgManage = "org.manage";

    public const string ProjectsRead = "projects.read";
    public const string ProjectsWrite = "projects.write";

    public const string ClientsRead = "clients.read";
    public const string ClientsWrite = "clients.write";

    public const string AuditRead = "audit.read";
    public const string DocumentsRead = "documents.read";
    public const string DocumentsWrite = "documents.write";

    public const string WorkersRead = "workers.read";
    public const string WorkersWrite = "workers.write";
    public const string TradesManage = "trades.manage";

    public const string TasksRead = "tasks.read";
    public const string TasksWrite = "tasks.write";
    public const string TasksAssign = "tasks.assign";
    public const string TasksApprove = "tasks.approve";

    public const string AttendanceRead = "attendance.read";
    public const string AttendanceWrite = "attendance.write";
    public const string AttendanceOverride = "attendance.override";

    public const string SubcontractorsRead = "subcontractors.read";
    public const string SubcontractorsWrite = "subcontractors.write";
    public const string ContractsRead = "contracts.read";
    public const string ContractsWrite = "contracts.write";
    public const string ContractsProgress = "contracts.progress";
    public const string ContractsApprove = "contracts.approve";

    public const string SiteReportsRead = "sitereports.read";
    public const string SiteReportsWrite = "sitereports.write";
    public const string SiteReportsReview = "sitereports.review";

    public const string InventoryRead = "inventory.read";
    public const string InventoryWrite = "inventory.write";
    public const string InventoryAdjust = "inventory.adjust";
    public const string InventoryMaster = "inventory.master";

    public const string PurchasingRead = "purchasing.read";
    public const string PurchasingRequest = "purchasing.request";
    public const string PurchasingManage = "purchasing.manage";
    public const string PurchasingApprove = "purchasing.approve";
    public const string PurchasingReceive = "purchasing.receive";

    public const string FinanceRead = "finance.read";
    public const string FinanceRequest = "finance.request";
    public const string FinanceManage = "finance.manage";
    public const string FinanceApprove = "finance.approve";
    public const string FinancePay = "finance.pay";

    public const string PettyCashRead = "pettycash.read";
    public const string PettyCashWrite = "pettycash.write";
    public const string PettyCashManage = "pettycash.manage";

    public static readonly (string Code, string Module)[] All =
    {
        (UsersRead, "Users"),
        (UsersManage, "Users"),
        (RolesManage, "Roles"),
        (OrgManage, "Organization"),

        (ProjectsRead, "Projects"),
        (ProjectsWrite, "Projects"),

        (ClientsRead, "Clients"),
        (ClientsWrite, "Clients"),

        (AuditRead, "Audit"),
        (DocumentsRead, "Documents"),
        (DocumentsWrite, "Documents"),

        (WorkersRead, "Workforce"),
        (WorkersWrite, "Workforce"),
        (TradesManage, "Workforce"),

        (TasksRead, "Tasks"),
        (TasksWrite, "Tasks"),
        (TasksAssign, "Tasks"),
        (TasksApprove, "Tasks"),

        (AttendanceRead, "Attendance"),
        (AttendanceWrite, "Attendance"),
        (AttendanceOverride, "Attendance"),

        (SubcontractorsRead, "Subcontractors"),
        (SubcontractorsWrite, "Subcontractors"),
        (ContractsRead, "Subcontractors"),
        (ContractsWrite, "Subcontractors"),
        (ContractsProgress, "Subcontractors"),
        (ContractsApprove, "Subcontractors"),

        (SiteReportsRead, "Site reports"),
        (SiteReportsWrite, "Site reports"),
        (SiteReportsReview, "Site reports"),

        (InventoryRead, "Inventory"),
        (InventoryWrite, "Inventory"),
        (InventoryAdjust, "Inventory"),
        (InventoryMaster, "Inventory"),

        (PurchasingRead, "Purchasing"),
        (PurchasingRequest, "Purchasing"),
        (PurchasingManage, "Purchasing"),
        (PurchasingApprove, "Purchasing"),
        (PurchasingReceive, "Purchasing"),

        (FinanceRead, "Finance"),
        (FinanceRequest, "Finance"),
        (FinanceManage, "Finance"),
        (FinanceApprove, "Finance"),
        (FinancePay, "Finance"),

        (PettyCashRead, "Petty cash"),
        (PettyCashWrite, "Petty cash"),
        (PettyCashManage, "Petty cash"),
    };

    // Assigned to the Manager role when each permission is first seeded.
    // Admin changes made later are never overwritten.
    public static readonly string[] ManagerDefaults =
    {
        ProjectsRead,
        ClientsRead,

        WorkersRead,
        WorkersWrite,

        TasksRead,
        TasksWrite,

        AttendanceRead,
        AttendanceWrite,

        SubcontractorsRead,
        ContractsRead,
        ContractsProgress,

        SiteReportsRead,
        SiteReportsWrite,

        InventoryRead,
        InventoryWrite,

        PurchasingRead,
        PurchasingRequest,
        PurchasingReceive,

        FinanceRead,
        FinanceRequest,
        FinanceApprove,

        PettyCashRead,
        PettyCashWrite,

        DocumentsRead,
        DocumentsWrite,
    };
}
