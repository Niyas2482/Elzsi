
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Data.Seed;

public static class FinanceSetupSeeder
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
            var existingNames = await db.ExpenseCategories
                .Where(c => c.OrganizationId == orgId)
                .Select(c => c.Name)
                .ToListAsync(ct);

            // Add every missing default category.
            foreach (var name in FinanceRules.DefaultCategories)
            {
                if (existingNames.Contains(name))
                    continue;

                db.ExpenseCategories.Add(new ExpenseCategory
                {
                    OrganizationId = orgId,
                    Name = name
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
