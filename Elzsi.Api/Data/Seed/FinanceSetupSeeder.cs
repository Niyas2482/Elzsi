using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Data.Seed;

// Makes sure every organization has the standard expense categories.
// Safe to run on every start: it only adds what is missing and never changes what exists.
public static class FinanceSetupSeeder
{
    public static async Task EnsureAsync(AppDbContext db, CancellationToken ct = default)
    {
        var orgIds = await db.Organizations.Select(o => o.Id).ToListAsync(ct);

        foreach (var orgId in orgIds)
        {
            var existing = await db.ExpenseCategories.Where(c => c.OrganizationId == orgId).Select(c => c.Name).ToListAsync(ct);
            if (FinanceRules.DefaultCategories.Any(n => existing.Contains(n))) continue;   // already set up

            foreach (var name in FinanceRules.DefaultCategories)
                db.ExpenseCategories.Add(new ExpenseCategory { OrganizationId = orgId, Name = name });
        }

        await db.SaveChangesAsync(ct);
    }
}