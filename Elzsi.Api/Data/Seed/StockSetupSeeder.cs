
using Elzsi.Api.Constants;
using Elzsi.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Data.Seed;

public static class StockSetupSeeder
{
    public static async Task EnsureAsync(
        AppDbContext db,
        CancellationToken ct = default)
    {
        var orgIds = await db.Organizations
            .Select(o => o.Id)
            .ToListAsync(ct);

        foreach (var orgId in orgIds)
        {
            // Add each missing standard unit.
            var unitCodes = await db.UnitsOfMeasure
                .Where(u => u.OrganizationId == orgId)
                .Select(u => u.Code)
                .ToListAsync(ct);

            foreach (var (code, name, decimals) in DefaultStock.Units)
            {
                if (unitCodes.Contains(code))
                    continue;

                db.UnitsOfMeasure.Add(new UnitOfMeasure
                {
                    OrganizationId = orgId,
                    Code = code,
                    Name = name,
                    DecimalPlaces = decimals
                });
            }

            // Add each missing material category.
            var categoryNames = await db.MaterialCategories
                .Where(c => c.OrganizationId == orgId)
                .Select(c => c.Name)
                .ToListAsync(ct);

            foreach (var name in DefaultStock.Categories)
            {
                if (categoryNames.Contains(name))
                    continue;

                db.MaterialCategories.Add(new MaterialCategory
                {
                    OrganizationId = orgId,
                    Name = name
                });
            }

            // Ensure a main warehouse exists.
            var hasWarehouse = await db.InventoryLocations
                .AnyAsync(
                    l => l.OrganizationId == orgId &&
                         l.LocationType == LocationType.Warehouse,
                    ct);

            if (!hasWarehouse)
            {
                db.InventoryLocations.Add(new InventoryLocation
                {
                    OrganizationId = orgId,
                    Name = DefaultStock.MainWarehouse,
                    LocationType = LocationType.Warehouse
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
