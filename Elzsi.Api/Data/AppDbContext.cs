using Elzsi.Api.Entities;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;

namespace Elzsi.Api.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    protected AppDbContext(DbContextOptions options)
        : base(options)
    {
    }
    private void UpdateRowVersionTokens()
    {
        foreach (var entry in ChangeTracker.Entries())
        {
            if (entry.State != EntityState.Added &&
                entry.State != EntityState.Modified)
            {
                continue;
            }

            var rowVersionProperty = entry.Metadata.FindProperty("RowVersion");

            if (rowVersionProperty == null ||
                rowVersionProperty.ClrType != typeof(byte[]))
            {
                continue;
            }

            entry.Property("RowVersion").CurrentValue =
                RandomNumberGenerator.GetBytes(16);
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        UpdateRowVersionTokens();

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        UpdateRowVersionTokens();

        return base.SaveChangesAsync(
            acceptAllChangesOnSuccess,
            cancellationToken);
    }

    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Client> Clients => Set<Client>();
    public DbSet<Project> Projects => Set<Project>();
    public DbSet<ProjectMember> ProjectMembers => Set<ProjectMember>();
    public DbSet<WorkerTrade> WorkerTrades => Set<WorkerTrade>();
    public DbSet<Worker> Workers => Set<Worker>();
    public DbSet<WorkerProjectAssignment> WorkerProjectAssignments => Set<WorkerProjectAssignment>();
    public DbSet<DocumentSequence> DocumentSequences => Set<DocumentSequence>();
    public DbSet<TaskItem> TaskItems => Set<TaskItem>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();
    public DbSet<AttendanceCorrection> AttendanceCorrections => Set<AttendanceCorrection>();
    public DbSet<Subcontractor> Subcontractors => Set<Subcontractor>();
    public DbSet<SubcontractContract> SubcontractContracts => Set<SubcontractContract>();
    public DbSet<ContractVariation> ContractVariations => Set<ContractVariation>();
    public DbSet<SiteReport> SiteReports => Set<SiteReport>();
    public DbSet<SiteReportEvent> SiteReportEvents => Set<SiteReportEvent>();
    public DbSet<UnitOfMeasure> UnitsOfMeasure => Set<UnitOfMeasure>();
    public DbSet<MaterialCategory> MaterialCategories => Set<MaterialCategory>();
    public DbSet<Material> Materials => Set<Material>();
    public DbSet<InventoryLocation> InventoryLocations => Set<InventoryLocation>();
    public DbSet<StockBalance> StockBalances => Set<StockBalance>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<PurchaseRequestLine> PurchaseRequestLines => Set<PurchaseRequestLine>();
    public DbSet<Quotation> Quotations => Set<Quotation>();
    public DbSet<QuotationLine> QuotationLines => Set<QuotationLine>();
    public DbSet<PurchaseOrder> PurchaseOrders => Set<PurchaseOrder>();
    public DbSet<PurchaseOrderLine> PurchaseOrderLines => Set<PurchaseOrderLine>();
    public DbSet<GoodsReceipt> GoodsReceipts => Set<GoodsReceipt>();
    public DbSet<GoodsReceiptLine> GoodsReceiptLines => Set<GoodsReceiptLine>();
    public DbSet<ExpenseCategory> ExpenseCategories => Set<ExpenseCategory>();
    public DbSet<BudgetLine> BudgetLines => Set<BudgetLine>();
    public DbSet<BudgetRevision> BudgetRevisions => Set<BudgetRevision>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<ApprovalLimit> ApprovalLimits => Set<ApprovalLimit>();
    public DbSet<SupplierBill> SupplierBills => Set<SupplierBill>();
    public DbSet<SupplierBillLine> SupplierBillLines => Set<SupplierBillLine>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<ClientInvoice> ClientInvoices => Set<ClientInvoice>();
    public DbSet<ClientReceipt> ClientReceipts => Set<ClientReceipt>();
    public DbSet<PettyCashAccount> PettyCashAccounts => Set<PettyCashAccount>();
    public DbSet<PettyCashTransaction> PettyCashTransactions => Set<PettyCashTransaction>();
    public DbSet<ProjectDocument> Documents => Set<ProjectDocument>();
    public DbSet<DocumentVersion> DocumentVersions => Set<DocumentVersion>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<PasswordResetToken> PasswordResetTokens => Set<PasswordResetToken>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Organization>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Code).HasMaxLength(30).IsRequired();
            e.Property(x => x.GstNumber).HasMaxLength(15);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<User>(e =>
        {
            e.Property(x => x.Email).HasMaxLength(256).IsRequired();
            e.Property(x => x.NormalizedEmail).HasMaxLength(256).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.PasswordHash).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.NormalizedEmail).IsUnique();
        });

        b.Entity<Role>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.NormalizedName).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasIndex(x => x.NormalizedName).IsUnique();
        });

        b.Entity<Permission>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(100).IsRequired();
            e.Property(x => x.Module).HasMaxLength(50).IsRequired();
            e.Property(x => x.Description).HasMaxLength(300);
            e.HasIndex(x => x.Code).IsUnique();
        });

        b.Entity<UserRole>(e => e.HasKey(x => new { x.UserId, x.RoleId }));
        b.Entity<RolePermission>(e => e.HasKey(x => new { x.RoleId, x.PermissionId }));

        b.Entity<RefreshToken>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.Property(x => x.Panel).HasMaxLength(20).IsRequired();
            e.Property(x => x.CreatedByIp).HasMaxLength(45);
            e.HasIndex(x => x.TokenHash).IsUnique();
        });
        b.Entity<AuditLog>(e =>
        {
            e.Property(x => x.Action).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityType).HasMaxLength(100).IsRequired();
            e.Property(x => x.EntityId).HasMaxLength(64);
            e.Property(x => x.IpAddress).HasMaxLength(45);
            e.HasIndex(x => new { x.OrganizationId, x.EntityType, x.EntityId });
            e.HasIndex(x => new { x.OrganizationId, x.OccurredAt });
        });

        b.Entity<Client>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.GstNumber).HasMaxLength(15);
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
        });

        b.Entity<Project>(e =>
        {
            e.Property(x => x.ProjectCode).HasMaxLength(30).IsRequired();
            e.Property(x => x.ProjectName).HasMaxLength(200).IsRequired();
            e.Property(x => x.SiteAddress).HasMaxLength(500).IsRequired();
            e.Property(x => x.City).HasMaxLength(100).IsRequired();
            e.Property(x => x.Category).HasMaxLength(50).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.ApprovedBudget).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion).IsConcurrencyToken().ValueGeneratedNever();
            e.HasIndex(x => new { x.OrganizationId, x.ProjectCode }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.Status });
            e.HasIndex(x => x.ManagerId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Projects_Dates", "\"EndDate\" >= \"StartDate\"");
                t.HasCheckConstraint("CK_Projects_Budget", "\"ApprovedBudget\" >= 0");
            });
        });

        b.Entity<ProjectMember>(e =>
        {
            e.HasIndex(x => new { x.ProjectId, x.UserId }).IsUnique();
            e.HasIndex(x => new { x.UserId, x.IsActive });
        });

        // ---------- Workforce ----------

        b.Entity<WorkerTrade>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
        });

        b.Entity<Worker>(e =>
        {
            e.Property(x => x.WorkerCode).HasMaxLength(30).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(150).IsRequired();
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.WageRate).HasPrecision(18, 2);
            e.Property(x => x.WageType).HasConversion<byte>();
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.OrganizationId, x.WorkerCode }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.Status });
            e.HasIndex(x => x.TradeId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Workers_Wage", "\"WageRate\" >= 0");
                t.HasCheckConstraint("CK_Workers_Dates", "\"LeavingDate\" IS NULL OR \"LeavingDate\" >= \"JoiningDate\"");
            });
        });

        b.Entity<WorkerProjectAssignment>(e =>
        {
            e.HasIndex(x => new { x.WorkerId, x.ProjectId });
            e.HasIndex(x => new { x.ProjectId, x.ToDate });
            e.ToTable(t => t.HasCheckConstraint("CK_WorkerAssignments_Dates", "\"ToDate\" IS NULL OR \"ToDate\" >= \"FromDate\""));
        });

        b.Entity<DocumentSequence>(e =>
        {
            e.HasKey(x => new { x.OrganizationId, x.SequenceKey });
            e.Property(x => x.SequenceKey).HasMaxLength(50);
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever(); e.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId);
        });

        // ---------- Tasks ----------

        b.Entity<TaskItem>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.Property(x => x.Priority).HasConversion<byte>();
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasOne(x => x.ParentTask).WithMany(x => x.SubTasks).HasForeignKey(x => x.ParentTaskId);
            e.HasOne(x => x.AssigneeUser).WithMany().HasForeignKey(x => x.AssigneeUserId);
            e.HasOne(x => x.AssigneeWorker).WithMany().HasForeignKey(x => x.AssigneeWorkerId);

            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.AssigneeUserId, x.DueDate });
            e.HasIndex(x => x.AssigneeWorkerId);
            e.HasIndex(x => x.ParentTaskId);
            e.HasIndex(x => new { x.OrganizationId, x.IsActive });

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_TaskItems_Progress", "\"ProgressPercent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_TaskItems_Completed", "\"Status\" <> 3 OR \"ProgressPercent\" = 100");
                t.HasCheckConstraint("CK_TaskItems_OneAssignee", "\"AssigneeUserId\" IS NULL OR \"AssigneeWorkerId\" IS NULL");
                t.HasCheckConstraint("CK_TaskItems_MainTaskNoWorker", "\"ParentTaskId\" IS NOT NULL OR \"AssigneeWorkerId\" IS NULL");
                t.HasCheckConstraint("CK_TaskItems_Dates", "\"StartDate\" IS NULL OR \"DueDate\" >= \"StartDate\"");
                t.HasCheckConstraint("CK_TaskItems_NotOwnParent", "\"ParentTaskId\" IS NULL OR \"ParentTaskId\" <> \"Id\"");
            });
        });

        // ---------- Attendance ----------

        b.Entity<AttendanceRecord>(e =>
        {
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.HoursWorked).HasPrecision(4, 2);
            e.Property(x => x.OvertimeHours).HasPrecision(4, 2);
            e.Property(x => x.Remarks).HasMaxLength(500);
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            // The database itself refuses a second record for the same worker, project and day.
            e.HasIndex(x => new { x.WorkerId, x.ProjectId, x.AttendanceDate }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.AttendanceDate });
            e.HasIndex(x => new { x.OrganizationId, x.AttendanceDate });

            // Status values: 0 Present, 1 Absent, 2 HalfDay, 3 Overtime, 4 Leave
            e.ToTable("Attendance", t =>
            {
                t.HasCheckConstraint("CK_Attendance_Hours", "\"HoursWorked\" IS NULL OR (\"HoursWorked\" > 0 AND \"HoursWorked\" <= 24)");
                t.HasCheckConstraint("CK_Attendance_Overtime", "\"OvertimeHours\" >= 0 AND \"OvertimeHours\" <= COALESCE(\"HoursWorked\", 0)");
                t.HasCheckConstraint("CK_Attendance_OvertimeStatus", "\"Status\" <> 3 OR \"OvertimeHours\" > 0");
                t.HasCheckConstraint("CK_Attendance_OvertimeOnly", "\"Status\" = 3 OR \"OvertimeHours\" = 0");
                t.HasCheckConstraint("CK_Attendance_NoHoursWhenAway", "\"Status\" NOT IN (1, 4) OR \"HoursWorked\" IS NULL");
                t.HasCheckConstraint("CK_Attendance_HoursWhenPresent", "\"Status\" IN (1, 4) OR \"HoursWorked\" IS NOT NULL");
            });
        });

        b.Entity<AttendanceCorrection>(e =>
        {
            e.Property(x => x.OldStatus).HasConversion<byte>();
            e.Property(x => x.NewStatus).HasConversion<byte>();
            e.Property(x => x.OldHoursWorked).HasPrecision(4, 2);
            e.Property(x => x.NewHoursWorked).HasPrecision(4, 2);
            e.Property(x => x.OldOvertimeHours).HasPrecision(4, 2);
            e.Property(x => x.NewOvertimeHours).HasPrecision(4, 2);
            e.Property(x => x.OldRemarks).HasMaxLength(500);
            e.Property(x => x.NewRemarks).HasMaxLength(500);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.HasIndex(x => x.AttendanceId);
        });

        // ---------- Subcontractors and contracts ----------

        b.Entity<Subcontractor>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ContactPerson).HasMaxLength(150);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.GstNumber).HasMaxLength(15);
            e.Property(x => x.PanNumber).HasMaxLength(10);
            e.Property(x => x.Address).HasMaxLength(500);
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
        });

        b.Entity<SubcontractContract>(e =>
        {
            e.Property(x => x.ContractNumber).HasMaxLength(40).IsRequired();
            e.Property(x => x.Scope).HasMaxLength(1000).IsRequired();
            e.Property(x => x.ContractValue).HasPrecision(18, 2);
            e.Property(x => x.RetentionPercent).HasPrecision(5, 2);
            e.Property(x => x.CompletionPercent).HasPrecision(5, 2);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.OrganizationId, x.ContractNumber }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.SubcontractorId, x.Status });

            // Status values: 0 Draft, 1 Active, 2 Completed, 3 Terminated
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Contracts_Value", "\"ContractValue\" > 0");
                t.HasCheckConstraint("CK_Contracts_Retention", "\"RetentionPercent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_Contracts_Completion", "\"CompletionPercent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_Contracts_Dates", "\"EndDate\" >= \"StartDate\"");
                t.HasCheckConstraint("CK_Contracts_CompletedIs100", "\"Status\" <> 2 OR \"CompletionPercent\" = 100");
            });
        });

        b.Entity<ContractVariation>(e =>
        {
            e.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.DecisionNote).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.ContractId, x.VariationNumber }).IsUnique();

            // Status values: 0 Pending, 1 Approved, 2 Rejected
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Variations_Amount", "\"Amount\" <> 0");
                t.HasCheckConstraint("CK_Variations_Decided", "\"Status\" = 0 OR (\"DecidedBy\" IS NOT NULL AND \"DecidedAt\" IS NOT NULL)");
            });
        });

        // ---------- Site reports ----------

        b.Entity<SiteReport>(e =>
        {
            e.Property(x => x.WeatherCondition).HasMaxLength(50);
            e.Property(x => x.WorkCompleted).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Delays).HasMaxLength(2000);
            e.Property(x => x.SafetyIssues).HasMaxLength(2000);
            e.Property(x => x.NextDayPlan).HasMaxLength(2000);
            e.Property(x => x.ReviewNote).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            // One report per project, day and author.
            e.HasIndex(x => new { x.ProjectId, x.ReportDate, x.CreatedBy }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.ReportDate });
            e.HasIndex(x => new { x.OrganizationId, x.Status });

            // Status values: 0 Draft, 1 Submitted, 2 Reviewed, 3 Returned
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_SiteReports_Workforce", "\"WorkforceCount\" >= 0");
                t.HasCheckConstraint("CK_SiteReports_Submitted", "\"Status\" = 0 OR \"SubmittedAt\" IS NOT NULL");
                t.HasCheckConstraint("CK_SiteReports_Reviewed", "\"Status\" NOT IN (2, 3) OR (\"ReviewedBy\" IS NOT NULL AND \"ReviewedAt\" IS NOT NULL)");
                t.HasCheckConstraint("CK_SiteReports_ReturnNote", "\"Status\" <> 3 OR \"ReviewNote\" IS NOT NULL");
            });
        });

        b.Entity<SiteReportEvent>(e =>
        {
            e.Property(x => x.Action).HasConversion<byte>();
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => x.SiteReportId);
        });

        // ---------- Materials and stock ----------

        b.Entity<UnitOfMeasure>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(10).IsRequired();
            e.Property(x => x.Name).HasMaxLength(50).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Code }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Units_Decimals", "\"DecimalPlaces\" BETWEEN 0 AND 3"));
        });

        b.Entity<MaterialCategory>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
        });

        b.Entity<Material>(e =>
        {
            e.Property(x => x.MaterialCode).HasMaxLength(30).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.StandardUnitCost).HasPrecision(18, 4);
            e.Property(x => x.MinimumStock).HasPrecision(18, 3);
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.OrganizationId, x.MaterialCode }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
            e.HasIndex(x => x.CategoryId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Materials_Cost", "\"StandardUnitCost\" >= 0");
                t.HasCheckConstraint("CK_Materials_Minimum", "\"MinimumStock\" >= 0");
            });
        });

        b.Entity<InventoryLocation>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.LocationType).HasConversion<byte>();
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
            e.HasIndex(x => x.ProjectId);

            // LocationType values: 0 Warehouse, 1 ProjectSite
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Locations_SiteHasProject", "\"LocationType\" <> 1 OR \"ProjectId\" IS NOT NULL");
                t.HasCheckConstraint("CK_Locations_WarehouseNoProject", "\"LocationType\" <> 0 OR \"ProjectId\" IS NULL");
            });
        });

        b.Entity<StockBalance>(e =>
        {
            e.HasKey(x => new { x.MaterialId, x.LocationId });
            e.Property(x => x.QuantityOnHand).HasPrecision(18, 3);
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever(); e.HasIndex(x => x.LocationId);

            // The database itself refuses to let stock go below zero.
            e.ToTable(t => t.HasCheckConstraint("CK_StockBalances_NotNegative", "\"QuantityOnHand\" >= 0"));
        });

        b.Entity<StockMovement>(e =>
        {
            e.Property(x => x.MovementType).HasConversion<byte>();
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 4);
            e.Property(x => x.CountedQuantity).HasPrecision(18, 3);
            e.Property(x => x.SystemQuantity).HasPrecision(18, 3);
            e.Property(x => x.Reference).HasMaxLength(100);
            e.Property(x => x.ReferenceType).HasMaxLength(50);
            e.Property(x => x.Reason).HasMaxLength(500);

            e.HasOne(x => x.SourceLocation).WithMany().HasForeignKey(x => x.SourceLocationId);
            e.HasOne(x => x.DestinationLocation).WithMany().HasForeignKey(x => x.DestinationLocationId);
            e.HasOne<StockMovement>().WithMany().HasForeignKey(x => x.ReversesMovementId);

            // A movement can be reversed only once. A replayed request key returns the same movement.
            e.HasIndex(x => x.ReversesMovementId).IsUnique().HasFilter("\"ReversesMovementId\" IS NOT NULL");
            e.HasIndex(x => new { x.OrganizationId, x.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
            e.HasIndex(x => new { x.OrganizationId, x.MaterialId, x.TransactionDate });
            e.HasIndex(x => new { x.ProjectId, x.TransactionDate });
            e.HasIndex(x => x.SourceLocationId);
            e.HasIndex(x => x.DestinationLocationId);

            // MovementType values: 0 Receipt, 1 Issue, 2 Transfer, 3 Return, 4 Adjustment, 5 StockCount, 6 Reversal
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_StockMovements_Quantity", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_StockMovements_Locations",
                    "(\"MovementType\" IN (0, 3) AND \"SourceLocationId\" IS NULL AND \"DestinationLocationId\" IS NOT NULL) " +
                    "OR (\"MovementType\" = 1 AND \"SourceLocationId\" IS NOT NULL AND \"DestinationLocationId\" IS NULL) " +
                    "OR (\"MovementType\" = 2 AND \"SourceLocationId\" IS NOT NULL AND \"DestinationLocationId\" IS NOT NULL AND \"SourceLocationId\" <> \"DestinationLocationId\") " +
                    "OR (\"MovementType\" IN (4, 5) AND ((\"SourceLocationId\" IS NULL AND \"DestinationLocationId\" IS NOT NULL) OR (\"SourceLocationId\" IS NOT NULL AND \"DestinationLocationId\" IS NULL))) " +
                    "OR (\"MovementType\" = 6 AND (\"SourceLocationId\" IS NOT NULL OR \"DestinationLocationId\" IS NOT NULL))");
                t.HasCheckConstraint("CK_StockMovements_IssueProject", "\"MovementType\" <> 1 OR \"ProjectId\" IS NOT NULL");
                t.HasCheckConstraint("CK_StockMovements_ReasonNeeded", "\"MovementType\" NOT IN (4, 5, 6) OR \"Reason\" IS NOT NULL");
                t.HasCheckConstraint("CK_StockMovements_ReversalLink", "\"MovementType\" <> 6 OR \"ReversesMovementId\" IS NOT NULL");
            });
        });

        // ---------- Purchasing: suppliers, requests, quotations ----------

        b.Entity<Supplier>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.ContactPerson).HasMaxLength(150);
            e.Property(x => x.Phone).HasMaxLength(20);
            e.Property(x => x.Email).HasMaxLength(256);
            e.Property(x => x.GstNumber).HasMaxLength(15);
            e.Property(x => x.PanNumber).HasMaxLength(10);
            e.Property(x => x.Address).HasMaxLength(500);
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Suppliers_PaymentTerms", "\"PaymentTermsDays\" BETWEEN 0 AND 365"));
        });

        b.Entity<PurchaseRequest>(e =>
        {
            e.Property(x => x.PrNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.DecisionNote).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.Priority).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasMany(x => x.Lines).WithOne(l => l.PurchaseRequest).HasForeignKey(l => l.PurchaseRequestId);

            e.HasIndex(x => new { x.OrganizationId, x.PrNumber }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.OrganizationId, x.Status });

            // Status values: 0 Draft, 1 Submitted, 2 Approved, 3 Rejected, 4 Cancelled, 5 Ordered
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PurchaseRequests_Submitted", "\"Status\" IN (0, 4) OR \"SubmittedAt\" IS NOT NULL");
                t.HasCheckConstraint("CK_PurchaseRequests_Decided", "\"Status\" NOT IN (2, 3, 5) OR (\"DecidedBy\" IS NOT NULL AND \"DecidedAt\" IS NOT NULL)");
                t.HasCheckConstraint("CK_PurchaseRequests_RejectNote", "\"Status\" <> 3 OR \"DecisionNote\" IS NOT NULL");
            });
        });

        b.Entity<PurchaseRequestLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.Note).HasMaxLength(300);
            e.HasIndex(x => new { x.PurchaseRequestId, x.MaterialId }).IsUnique();   // one line per material
            e.ToTable(t => t.HasCheckConstraint("CK_PrLines_Quantity", "\"Quantity\" > 0"));
        });

        b.Entity<Quotation>(e =>
        {
            e.Property(x => x.QuotationNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasMany(x => x.Lines).WithOne(l => l.Quotation).HasForeignKey(l => l.QuotationId);

            e.HasIndex(x => new { x.OrganizationId, x.QuotationNumber }).IsUnique();
            e.HasIndex(x => new { x.PurchaseRequestId, x.SupplierId }).IsUnique();   // one quotation per supplier per request
            e.HasIndex(x => x.SupplierId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Quotations_Dates", "\"ValidUntil\" IS NULL OR \"ValidUntil\" >= \"QuotationDate\"");
                t.HasCheckConstraint("CK_Quotations_Delivery", "\"DeliveryDays\" IS NULL OR \"DeliveryDays\" BETWEEN 0 AND 365");
                t.HasCheckConstraint("CK_Quotations_Terms", "\"PaymentTermsDays\" IS NULL OR \"PaymentTermsDays\" BETWEEN 0 AND 365");
            });
        });

        b.Entity<QuotationLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.TaxPercent).HasPrecision(5, 2);
            e.Property(x => x.LineAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);

            e.HasIndex(x => new { x.QuotationId, x.PurchaseRequestLineId }).IsUnique();
            e.HasIndex(x => x.PurchaseRequestLineId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_QuotationLines_Quantity", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_QuotationLines_Price", "\"UnitPrice\" >= 0");
                t.HasCheckConstraint("CK_QuotationLines_Tax", "\"TaxPercent\" BETWEEN 0 AND 100");
            });
        });

        // ---------- Purchasing: orders and goods receipts ----------

        b.Entity<PurchaseOrder>(e =>
        {
            e.Property(x => x.PoNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.ClosureNote).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasMany(x => x.Lines).WithOne(l => l.PurchaseOrder).HasForeignKey(l => l.PurchaseOrderId);
            e.HasOne(x => x.Quotation).WithMany().HasForeignKey(x => x.QuotationId);

            e.HasIndex(x => new { x.OrganizationId, x.PoNumber }).IsUnique();
            e.HasIndex(x => x.PurchaseRequestId);
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => x.SupplierId);

            // Status values: 0 Draft, 1 Approved, 2 PartiallyReceived, 3 Received, 4 Closed, 5 Cancelled
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PurchaseOrders_Terms", "\"PaymentTermsDays\" BETWEEN 0 AND 365");
                t.HasCheckConstraint("CK_PurchaseOrders_Dates", "\"ExpectedDeliveryDate\" IS NULL OR \"ExpectedDeliveryDate\" >= \"OrderDate\"");
                t.HasCheckConstraint("CK_PurchaseOrders_Approved", "\"Status\" IN (0, 5) OR (\"ApprovedBy\" IS NOT NULL AND \"ApprovedAt\" IS NOT NULL)");
                t.HasCheckConstraint("CK_PurchaseOrders_Closed", "\"Status\" NOT IN (4, 5) OR (\"ClosedBy\" IS NOT NULL AND \"ClosedAt\" IS NOT NULL AND \"ClosureNote\" IS NOT NULL)");
            });
        });

        b.Entity<PurchaseOrderLine>(e =>
        {
            e.Property(x => x.OrderedQuantity).HasPrecision(18, 3);
            e.Property(x => x.AcceptedQuantity).HasPrecision(18, 3);
            e.Property(x => x.RejectedQuantity).HasPrecision(18, 3);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.TaxPercent).HasPrecision(5, 2);
            e.Property(x => x.LineAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.PurchaseOrderId, x.PurchaseRequestLineId }).IsUnique();
            e.HasIndex(x => x.PurchaseRequestLineId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PoLines_Quantity", "\"OrderedQuantity\" > 0");
                t.HasCheckConstraint("CK_PoLines_Price", "\"UnitPrice\" >= 0");
                t.HasCheckConstraint("CK_PoLines_Tax", "\"TaxPercent\" BETWEEN 0 AND 100");
                // The database itself refuses to accept more than was ordered.
                t.HasCheckConstraint("CK_PoLines_Received", "\"AcceptedQuantity\" >= 0 AND \"AcceptedQuantity\" <= \"OrderedQuantity\" AND \"RejectedQuantity\" >= 0");
            });
        });

        b.Entity<GoodsReceipt>(e =>
        {
            e.Property(x => x.GrnNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.DeliveryNoteNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasMany(x => x.Lines).WithOne(l => l.GoodsReceipt).HasForeignKey(l => l.GoodsReceiptId);

            e.HasIndex(x => new { x.OrganizationId, x.GrnNumber }).IsUnique();
            e.HasIndex(x => x.PurchaseOrderId);
            e.HasIndex(x => new { x.ProjectId, x.ReceiptDate });
            e.HasIndex(x => new { x.OrganizationId, x.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");

            // Status values: 0 Posted, 1 Cancelled
            e.ToTable(t => t.HasCheckConstraint("CK_GoodsReceipts_Cancelled",
                "\"Status\" <> 1 OR (\"CancelledBy\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)"));
        });

        b.Entity<GoodsReceiptLine>(e =>
        {
            e.Property(x => x.AcceptedQuantity).HasPrecision(18, 3);
            e.Property(x => x.RejectedQuantity).HasPrecision(18, 3);
            e.Property(x => x.UnitCost).HasPrecision(18, 4);
            e.Property(x => x.RejectionReason).HasMaxLength(300);

            e.HasIndex(x => new { x.GoodsReceiptId, x.PurchaseOrderLineId }).IsUnique();
            e.HasIndex(x => x.PurchaseOrderLineId);
            e.HasIndex(x => x.StockMovementId).IsUnique().HasFilter("\"StockMovementId\" IS NOT NULL");

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_GrLines_Quantities", "\"AcceptedQuantity\" >= 0 AND \"RejectedQuantity\" >= 0 AND \"AcceptedQuantity\" + \"RejectedQuantity\" > 0");
                t.HasCheckConstraint("CK_GrLines_RejectionReason", "\"RejectedQuantity\" = 0 OR \"RejectionReason\" IS NOT NULL");
                t.HasCheckConstraint("CK_GrLines_Movement", "\"AcceptedQuantity\" = 0 OR \"StockMovementId\" IS NOT NULL");
            });
        });

        // ---------- Finance: categories, budgets, expenses, approval limits ----------

        b.Entity<ExpenseCategory>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.OrganizationId, x.Name }).IsUnique();
        });

        b.Entity<BudgetLine>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever(); e.HasIndex(x => new { x.ProjectId, x.CategoryId }).IsUnique();          // one budget per project and category
            e.HasIndex(x => x.CategoryId);
            e.ToTable(t => t.HasCheckConstraint("CK_BudgetLines_Amount", "\"Amount\" >= 0"));
        });

        b.Entity<BudgetRevision>(e =>
        {
            e.Property(x => x.OldAmount).HasPrecision(18, 2);
            e.Property(x => x.NewAmount).HasPrecision(18, 2);
            e.Property(x => x.Reason).HasMaxLength(500).IsRequired();
            e.HasIndex(x => new { x.ProjectId, x.CategoryId, x.ChangedAt });
        });

        b.Entity<Expense>(e =>
        {
            e.Property(x => x.ExpenseNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.Property(x => x.Vendor).HasMaxLength(200);
            e.Property(x => x.ReferenceNumber).HasMaxLength(100);
            e.Property(x => x.DecisionNote).HasMaxLength(500);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.PaymentMode).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.OrganizationId, x.ExpenseNumber }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.CategoryId, x.Status });
            e.HasIndex(x => new { x.OrganizationId, x.Status });
            e.HasIndex(x => x.ExpenseDate);

            // Status values: 0 Draft, 1 Submitted, 2 Approved, 3 Rejected, 4 Cancelled
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Expenses_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_Expenses_Submitted", "\"Status\" IN (0, 4) OR \"SubmittedAt\" IS NOT NULL");
                t.HasCheckConstraint("CK_Expenses_Decided", "\"Status\" NOT IN (2, 3) OR (\"DecidedBy\" IS NOT NULL AND \"DecidedAt\" IS NOT NULL)");
                t.HasCheckConstraint("CK_Expenses_RejectNote", "\"Status\" <> 3 OR \"DecisionNote\" IS NOT NULL");
            });
        });

        b.Entity<ApprovalLimit>(e =>
        {
            e.HasKey(x => x.UserId);
            e.Property(x => x.LimitAmount).HasPrecision(18, 2);
            e.ToTable(t => t.HasCheckConstraint("CK_ApprovalLimits_Amount", "\"LimitAmount\" > 0"));
        });

        // ---------- Finance: supplier bills and payments ----------

        b.Entity<SupplierBill>(e =>
        {
            e.Property(x => x.BillNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.SupplierInvoiceNumber).HasMaxLength(100).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.Property(x => x.SubTotal).HasPrecision(18, 2);
            e.Property(x => x.TaxTotal).HasPrecision(18, 2);
            e.Property(x => x.GrandTotal).HasPrecision(18, 2);
            e.Property(x => x.PaidAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasMany(x => x.Lines).WithOne(l => l.SupplierBill).HasForeignKey(l => l.SupplierBillId);

            e.HasIndex(x => new { x.OrganizationId, x.BillNumber }).IsUnique();
            // The supplier's invoice number is unique per supplier. A cancelled bill frees it.
            e.HasIndex(x => new { x.OrganizationId, x.SupplierId, x.SupplierInvoiceNumber }).IsUnique().HasFilter("\"Status\" <> 4");
            e.HasIndex(x => new { x.PurchaseOrderId, x.Status });
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.SupplierId, x.Status });
            e.HasIndex(x => x.DueDate);

            // Status values: 0 Draft, 1 Posted, 2 PartiallyPaid, 3 Paid, 4 Cancelled
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_SupplierBills_Totals", "\"SubTotal\" >= 0 AND \"TaxTotal\" >= 0 AND \"GrandTotal\" = \"SubTotal\" + \"TaxTotal\"");
                // The database itself refuses to accept more than the bill's total.
                t.HasCheckConstraint("CK_SupplierBills_Paid", "\"PaidAmount\" >= 0 AND \"PaidAmount\" <= \"GrandTotal\"");
                t.HasCheckConstraint("CK_SupplierBills_Dates", "\"DueDate\" >= \"BillDate\"");
                t.HasCheckConstraint("CK_SupplierBills_Posted", "\"Status\" = 0 OR \"PostedAt\" IS NOT NULL");
                t.HasCheckConstraint("CK_SupplierBills_Unpaid", "\"Status\" NOT IN (0, 4) OR \"PaidAmount\" = 0");
                t.HasCheckConstraint("CK_SupplierBills_StatusMatchesPaid",
                    "\"Status\" NOT IN (1, 2, 3) OR (\"Status\" = 1 AND \"PaidAmount\" = 0) " +
                    "OR (\"Status\" = 2 AND \"PaidAmount\" > 0 AND \"PaidAmount\" < \"GrandTotal\") " +
                    "OR (\"Status\" = 3 AND \"PaidAmount\" = \"GrandTotal\")");
                t.HasCheckConstraint("CK_SupplierBills_Cancelled",
                    "\"Status\" <> 4 OR (\"CancelledBy\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
            });
        });

        b.Entity<SupplierBillLine>(e =>
        {
            e.Property(x => x.Quantity).HasPrecision(18, 3);
            e.Property(x => x.UnitPrice).HasPrecision(18, 4);
            e.Property(x => x.TaxPercent).HasPrecision(5, 2);
            e.Property(x => x.LineAmount).HasPrecision(18, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.LineTotal).HasPrecision(18, 2);

            e.HasIndex(x => new { x.SupplierBillId, x.PurchaseOrderLineId }).IsUnique();   // a line only once per bill
            e.HasIndex(x => x.PurchaseOrderLineId);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_BillLines_Quantity", "\"Quantity\" > 0");
                t.HasCheckConstraint("CK_BillLines_Price", "\"UnitPrice\" >= 0");
                t.HasCheckConstraint("CK_BillLines_Tax", "\"TaxPercent\" BETWEEN 0 AND 100");
            });
        });

        b.Entity<SupplierPayment>(e =>
        {
            e.Property(x => x.PaymentNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.ReferenceNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.Property(x => x.PaymentMode).HasConversion<byte>();
            e.Property(x => x.Status).HasConversion<byte>();

            e.HasIndex(x => new { x.OrganizationId, x.PaymentNumber }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
            e.HasIndex(x => new { x.SupplierBillId, x.Status });
            e.HasIndex(x => x.PaymentDate);

            // Status values: 0 Posted, 1 Cancelled
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_SupplierPayments_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_SupplierPayments_Cancelled",
                    "\"Status\" <> 1 OR (\"CancelledBy\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
            });
        });

        // ---------- Finance: client invoices and receipts ----------

        b.Entity<ClientInvoice>(e =>
        {
            e.Property(x => x.InvoiceNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.ClientReferenceNumber).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.TaxPercent).HasPrecision(5, 2);
            e.Property(x => x.TaxAmount).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Property(x => x.ReceivedAmount).HasPrecision(18, 2);
            e.Property(x => x.Status).HasConversion<byte>();
            e.Property(x => x.RowVersion)
                .IsConcurrencyToken()
                .ValueGeneratedNever();
            e.HasIndex(x => new { x.OrganizationId, x.InvoiceNumber }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.Status });
            e.HasIndex(x => new { x.ClientId, x.Status });
            e.HasIndex(x => x.DueDate);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ClientInvoices_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_ClientInvoices_Tax", "\"TaxPercent\" BETWEEN 0 AND 100");
                t.HasCheckConstraint("CK_ClientInvoices_Dates", "\"DueDate\" >= \"InvoiceDate\"");
                t.HasCheckConstraint("CK_ClientInvoices_Received", "\"ReceivedAmount\" >= 0 AND \"ReceivedAmount\" <= \"TotalAmount\"");
                t.HasCheckConstraint("CK_ClientInvoices_Posted", "\"Status\" = 0 OR \"PostedAt\" IS NOT NULL");
                t.HasCheckConstraint("CK_ClientInvoices_Cancelled",
                    "\"Status\" <> 4 OR (\"CancelledBy\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
            });
        });

        b.Entity<ClientReceipt>(e =>
        {
            e.Property(x => x.ReceiptNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.ReferenceNumber).HasMaxLength(100);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.CancelReason).HasMaxLength(500);
            e.Property(x => x.PaymentMode).HasConversion<byte>();
            e.Property(x => x.Status).HasConversion<byte>();

            e.HasIndex(x => new { x.OrganizationId, x.ReceiptNumber }).IsUnique();
            e.HasIndex(x => new { x.OrganizationId, x.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
            e.HasIndex(x => new { x.ClientInvoiceId, x.Status });
            e.HasIndex(x => x.ReceiptDate);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ClientReceipts_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_ClientReceipts_Cancelled",
                    "\"Status\" <> 1 OR (\"CancelledBy\" IS NOT NULL AND \"CancelledAt\" IS NOT NULL AND \"CancelReason\" IS NOT NULL)");
            });
        });

        // ---------- Petty cash ----------

        b.Entity<PettyCashAccount>(e =>
        {
            e.Property(x => x.AccountNumber).HasMaxLength(30).IsRequired();
            e.Property(x => x.Name).HasMaxLength(200).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.OpeningBalance).HasPrecision(18, 2);
            e.Property(x => x.CurrentBalance).HasPrecision(18, 2);

            e.HasIndex(x => new { x.OrganizationId, x.AccountNumber }).IsUnique();
            e.HasIndex(x => new { x.ProjectId, x.IsActive });

            e.HasMany(x => x.Transactions).WithOne(t => t.Account)
             .HasForeignKey(t => t.AccountId).OnDelete(DeleteBehavior.Restrict);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PCA_Opening", "\"OpeningBalance\" >= 0");
            });
        });

        b.Entity<PettyCashTransaction>(e =>
        {
            e.Property(x => x.TxNumber).HasMaxLength(30);
            e.Property(x => x.Description).HasMaxLength(500).IsRequired();
            e.Property(x => x.ReferenceNumber).HasMaxLength(100);
            e.Property(x => x.VoucherNumber).HasMaxLength(100);
            e.Property(x => x.ReplenishNote).HasMaxLength(500);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.Property(x => x.BalanceAfter).HasPrecision(18, 2);
            e.Property(x => x.TxType).HasConversion<byte>();
            e.Property(x => x.ReplenishStatus).HasConversion<byte?>();

            e.HasIndex(x => new { x.AccountId, x.TransactionDate });
            e.HasIndex(x => new { x.OrganizationId, x.TxNumber })
             .IsUnique().HasFilter("\"TxNumber\" IS NOT NULL AND \"TxNumber\" != ''");

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_PCT_Amount", "\"Amount\" > 0");
                t.HasCheckConstraint("CK_PCT_Balance", "\"BalanceAfter\" >= 0");
            });
        });

        // ---------- Documents ----------

        b.Entity<ProjectDocument>(e =>
        {
            e.Property(x => x.EntityType).HasMaxLength(50).IsRequired();
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
            e.HasMany(x => x.Versions).WithOne(v => v.Document)
             .HasForeignKey(v => v.DocumentId).OnDelete(DeleteBehavior.Cascade);
            e.HasIndex(x => new { x.OrganizationId, x.EntityType, x.EntityId });
        });

        b.Entity<DocumentVersion>(e =>
        {
            e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
            e.Property(x => x.StoredPath).HasMaxLength(500).IsRequired();
            e.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
            e.HasIndex(x => new { x.DocumentId, x.VersionNumber }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_DocVersion_Size", "\"FileSizeBytes\" > 0"));
        });

        // ---------- Notifications ----------

        b.Entity<Notification>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Message).HasMaxLength(1000).IsRequired();
            e.Property(x => x.LinkUrl).HasMaxLength(500);
            e.Property(x => x.LinkLabel).HasMaxLength(100);
            e.Property(x => x.Type).HasConversion<byte>();
            e.HasIndex(x => new { x.UserId, x.IsRead, x.CreatedAt });
            e.HasIndex(x => new { x.OrganizationId, x.CreatedAt });
        });

        // ---------- Password reset tokens ----------

        b.Entity<PasswordResetToken>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => new { x.UserId, x.IsUsed });
            e.ToTable(t => t.HasCheckConstraint("CK_PRT_Expiry", "\"ExpiresAt\" > \"CreatedAt\""));
        });

        // Safety rule: nothing is ever deleted automatically when a parent row is deleted.
        foreach (var fk in b.Model.GetEntityTypes().SelectMany(t => t.GetForeignKeys()))
            fk.DeleteBehavior = DeleteBehavior.Restrict;
    }
}
