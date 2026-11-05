using Elzsi.Api.Constants;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Data.Seed;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config, bool seedUsers)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Seeder");

        await SeedPermissionsAndRolesAsync(db);
        if (seedUsers) await SeedUsersAsync(db, config, log);
        await SeedDefaultTradesAsync(db);
    }

    private static async Task SeedPermissionsAndRolesAsync(AppDbContext db)
    {
        // Permissions
        var existingCodes = await db.Permissions.Select(p => p.Code).ToListAsync();
        var newCodes = new List<string>();
        foreach (var (code, module) in Permissions.All)
        {
            if (existingCodes.Contains(code)) continue;
            db.Permissions.Add(new Permission { Code = code, Module = module });
            newCodes.Add(code);
        }
        await db.SaveChangesAsync();

        // Roles
        var existingRoles = await db.Roles.Select(r => r.Name).ToListAsync();
        foreach (var name in Roles.All)
            if (!existingRoles.Contains(name))
                db.Roles.Add(new Role { Name = name, NormalizedName = name.ToUpperInvariant(), IsSystem = true });
        await db.SaveChangesAsync();

        var permissionIds = await db.Permissions.ToDictionaryAsync(p => p.Code, p => p.Id);

        // Admin always holds every permission.
        var admin = await db.Roles.FirstAsync(r => r.Name == Roles.Admin);
        var adminHas = await db.RolePermissions.Where(rp => rp.RoleId == admin.Id)
            .Select(rp => rp.PermissionId).ToListAsync();
        foreach (var id in permissionIds.Values.Where(id => !adminHas.Contains(id)))
            db.RolePermissions.Add(new RolePermission { RoleId = admin.Id, PermissionId = id });

        // Manager: a brand-new permission that is on the default list is granted once, when it is created.
        var manager = await db.Roles.FirstAsync(r => r.Name == Roles.Manager);
        var managerHas = await db.RolePermissions.Where(rp => rp.RoleId == manager.Id)
            .Select(rp => rp.PermissionId).ToListAsync();
        foreach (var code in newCodes.Where(c => Permissions.ManagerDefaults.Contains(c)))
        {
            var id = permissionIds[code];
            if (!managerHas.Contains(id))
                db.RolePermissions.Add(new RolePermission { RoleId = manager.Id, PermissionId = id });
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedUsersAsync(AppDbContext db, IConfiguration config, ILogger log)
    {
        var adminEmail = config["Seed:AdminEmail"];
        var adminPassword = config["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
        {
            log.LogInformation("Seed:AdminEmail or Seed:AdminPassword not set. Skipping user seeding.");
            return;
        }

        var orgCode = config["Seed:OrgCode"] ?? "ELZSI";
        var org = await db.Organizations.FirstOrDefaultAsync(o => o.Code == orgCode);
        if (org is null)
        {
            org = new Organization { Name = config["Seed:OrgName"] ?? "My Company", Code = orgCode };
            db.Organizations.Add(org);
            await db.SaveChangesAsync();
        }

        await EnsureUserAsync(db, org, adminEmail, config["Seed:AdminName"] ?? "System Admin",
            adminPassword, Roles.Admin, log);

        var managerEmail = config["Seed:ManagerEmail"];
        var managerPassword = config["Seed:ManagerPassword"];
        if (!string.IsNullOrWhiteSpace(managerEmail) && !string.IsNullOrWhiteSpace(managerPassword))
            await EnsureUserAsync(db, org, managerEmail, config["Seed:ManagerName"] ?? "Test Manager",
                managerPassword, Roles.Manager, log);
    }

    private static async Task EnsureUserAsync(AppDbContext db, Organization org, string email, string fullName,
        string password, string roleName, ILogger log)
    {
        var normalized = email.Trim().ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedEmail == normalized)) return;

        if (!PasswordPolicy.IsValid(password, out var error))
            throw new InvalidOperationException($"Seed password for {email} is too weak: {error}");

        var role = await db.Roles.FirstAsync(r => r.Name == roleName);
        var user = new User
        {
            OrganizationId = org.Id,
            Email = email.Trim(),
            NormalizedEmail = normalized,
            FullName = fullName,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(password, 12)
        };
        user.UserRoles.Add(new UserRole { Role = role });
        db.Users.Add(user);
        await db.SaveChangesAsync();
        log.LogInformation("Seeded {Role} user {Email}", roleName, email);
    }

    // Every organization that has no trades yet gets the standard list.
    private static async Task SeedDefaultTradesAsync(AppDbContext db)
    {
        var orgIds = await db.Organizations.Select(o => o.Id).ToListAsync();
        foreach (var orgId in orgIds)
        {
            if (await db.WorkerTrades.AnyAsync(t => t.OrganizationId == orgId)) continue;
            foreach (var name in DefaultTrades.All)
                db.WorkerTrades.Add(new WorkerTrade { OrganizationId = orgId, Name = name });
        }
        await db.SaveChangesAsync();
    }

    // Every organization that has none yet gets the standard units, categories and a main warehouse.
    private static async Task SeedStockSetupAsync(AppDbContext db)
    {
        var orgIds = await db.Organizations.Select(o => o.Id).ToListAsync();
        foreach (var orgId in orgIds)
        {
            if (!await db.UnitsOfMeasure.AnyAsync(u => u.OrganizationId == orgId))
                foreach (var (code, name, decimals) in DefaultStock.Units)
                    db.UnitsOfMeasure.Add(new UnitOfMeasure { OrganizationId = orgId, Code = code, Name = name, DecimalPlaces = decimals });

            if (!await db.MaterialCategories.AnyAsync(c => c.OrganizationId == orgId))
                foreach (var name in DefaultStock.Categories)
                    db.MaterialCategories.Add(new MaterialCategory { OrganizationId = orgId, Name = name });

            if (!await db.InventoryLocations.AnyAsync(l => l.OrganizationId == orgId))
                db.InventoryLocations.Add(new InventoryLocation
                {
                    OrganizationId = orgId,
                    Name = DefaultStock.MainWarehouse,
                    LocationType = LocationType.Warehouse
                });
        }
        await db.SaveChangesAsync();
    }
}