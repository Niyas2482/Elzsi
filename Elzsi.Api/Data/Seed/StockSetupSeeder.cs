using Elzsi.Api.Constants;
using Elzsi.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Data.Seed;

// Makes sure every organization has the standard units, categories and a main warehouse.
// Safe to run on every start: it only adds what is missing and never changes what exists.
public static class StockSetupSeeder
{
    public static async Task EnsureAsync(AppDbContext db, CancellationToken ct = default)
    {
        var orgIds = await db.Organizations.Select(o => o.Id).ToListAsync(ct);

        foreach (var orgId in orgIds)
        {
            // Units: when none of the standard ones exist yet, add them all.
            var unitCodes = await db.UnitsOfMeasure.Where(u => u.OrganizationId == orgId).Select(u => u.Code).ToListAsync(ct);
            if (!DefaultStock.Units.Any(d => unitCodes.Contains(d.Code)))
                foreach (var (code, name, decimals) in DefaultStock.Units)
                    db.UnitsOfMeasure.Add(new UnitOfMeasure { OrganizationId = orgId, Code = code, Name = name, DecimalPlaces = decimals });

            // Categories: same rule.
            var categoryNames = await db.MaterialCategories.Where(c => c.OrganizationId == orgId).Select(c => c.Name).ToListAsync(ct);
            if (!DefaultStock.Categories.Any(n => categoryNames.Contains(n)))
                foreach (var name in DefaultStock.Categories)
                    db.MaterialCategories.Add(new MaterialCategory { OrganizationId = orgId, Name = name });

            // A company warehouse: add one when there is none.
            var hasWarehouse = await db.InventoryLocations
                .AnyAsync(l => l.OrganizationId == orgId && l.LocationType == LocationType.Warehouse, ct);
            if (!hasWarehouse)
                db.InventoryLocations.Add(new InventoryLocation
                {
                    OrganizationId = orgId,
                    Name = DefaultStock.MainWarehouse,
                    LocationType = LocationType.Warehouse
                });
        }

        await db.SaveChangesAsync(ct);
    }
}