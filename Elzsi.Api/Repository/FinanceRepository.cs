using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class FinanceRepository : IFinanceRepository
{
    private readonly AppDbContext _db;

    public FinanceRepository(AppDbContext db) => _db = db;

    // ---------- categories ----------

    public Task<List<ExpenseCategoryDto>> CategoriesAsync(long orgId, bool includeInactive, CancellationToken ct) =>
        _db.ExpenseCategories.AsNoTracking()
            .Where(c => c.OrganizationId == orgId && (includeInactive || c.IsActive))
            .OrderBy(c => c.Name)
            .Select(c => new ExpenseCategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                IsActive = c.IsActive,
                ExpenseCount = _db.Expenses.Count(x => x.CategoryId == c.Id)
            })
            .ToListAsync(ct);

    public Task<ExpenseCategory?> GetCategoryAsync(long id, long orgId, CancellationToken ct) =>
        _db.ExpenseCategories.FirstOrDefaultAsync(c => c.Id == id && c.OrganizationId == orgId, ct);

    public Task<bool> CategoryNameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct) =>
        _db.ExpenseCategories.AnyAsync(c => c.OrganizationId == orgId && c.Name == name && (excludeId == null || c.Id != excludeId), ct);

    public void AddCategory(ExpenseCategory category) => _db.ExpenseCategories.Add(category);

    // ---------- budgets ----------

    // One row per category: its budget on this project, what is approved and what is waiting.
    public async Task<List<BudgetCategoryDto>> BudgetRowsAsync(long orgId, long projectId, CancellationToken ct)
    {
        var rows = await _db.ExpenseCategories.AsNoTracking()
            .Where(c => c.OrganizationId == orgId)
            .OrderBy(c => c.Name)
            .Select(c => new BudgetCategoryDto
            {
                CategoryId = c.Id,
                CategoryName = c.Name,
                CategoryActive = c.IsActive,
                HasBudget = _db.BudgetLines.Any(b => b.ProjectId == projectId && b.CategoryId == c.Id),
                Budget = _db.BudgetLines.Where(b => b.ProjectId == projectId && b.CategoryId == c.Id)
                             .Select(b => (decimal?)b.Amount).FirstOrDefault() ?? 0m,
                RowVersion = _db.BudgetLines.Where(b => b.ProjectId == projectId && b.CategoryId == c.Id)
                                 .Select(b => b.RowVersion).FirstOrDefault(),
                Approved = _db.Expenses.Where(x => x.ProjectId == projectId && x.CategoryId == c.Id && x.Status == ExpenseStatus.Approved)
                               .Sum(x => (decimal?)x.Amount) ?? 0m,
                Pending = _db.Expenses.Where(x => x.ProjectId == projectId && x.CategoryId == c.Id && x.Status == ExpenseStatus.Submitted)
                              .Sum(x => (decimal?)x.Amount) ?? 0m
            })
            .ToListAsync(ct);

        // A switched-off category with nothing on this project is left out.
        return rows.Where(r => r.CategoryActive || r.HasBudget || r.Approved > 0 || r.Pending > 0).ToList();
    }

    public Task<BudgetLine?> GetBudgetLineAsync(long projectId, long categoryId, CancellationToken ct) =>
        _db.BudgetLines.FirstOrDefaultAsync(b => b.ProjectId == projectId && b.CategoryId == categoryId, ct);

    public async Task<decimal?> BudgetAmountAsync(long projectId, long categoryId, CancellationToken ct) =>
        await _db.BudgetLines.AsNoTracking()
            .Where(b => b.ProjectId == projectId && b.CategoryId == categoryId)
            .Select(b => (decimal?)b.Amount)
            .FirstOrDefaultAsync(ct);

    public async Task<decimal> AllocatedAsync(long projectId, long? excludeCategoryId, CancellationToken ct) =>
        await _db.BudgetLines.AsNoTracking()
            .Where(b => b.ProjectId == projectId && (excludeCategoryId == null || b.CategoryId != excludeCategoryId))
            .SumAsync(b => (decimal?)b.Amount, ct) ?? 0m;

    public async Task<decimal> ApprovedSpendAsync(long projectId, long categoryId, long? excludeExpenseId, CancellationToken ct) =>
        await _db.Expenses.AsNoTracking()
            .Where(e => e.ProjectId == projectId && e.CategoryId == categoryId && e.Status == ExpenseStatus.Approved
                        && (excludeExpenseId == null || e.Id != excludeExpenseId))
            .SumAsync(e => (decimal?)e.Amount, ct) ?? 0m;

    public Task<List<BudgetRevisionDto>> RevisionsAsync(long projectId, CancellationToken ct) =>
        _db.BudgetRevisions.AsNoTracking()
            .Where(r => r.ProjectId == projectId)
            .OrderByDescending(r => r.ChangedAt).ThenByDescending(r => r.Id)
            .Select(r => new BudgetRevisionDto
            {
                Id = r.Id,
                CategoryId = r.CategoryId,
                CategoryName = r.Category.Name,
                OldAmount = r.OldAmount,
                NewAmount = r.NewAmount,
                Reason = r.Reason,
                ChangedByName = _db.Users.Where(u => u.Id == r.ChangedBy).Select(u => u.FullName).FirstOrDefault(),
                ChangedAt = r.ChangedAt
            })
            .ToListAsync(ct);

    public void AddBudgetLine(BudgetLine line) => _db.BudgetLines.Add(line);
    public void AddRevision(BudgetRevision revision) => _db.BudgetRevisions.Add(revision);

    public void SetOriginalRowVersion(BudgetLine line, byte[] rowVersion) =>
        _db.Entry(line).Property(b => b.RowVersion).OriginalValue = rowVersion;

    // ---------- approval limits ----------

    public Task<List<ApprovalLimitDto>> LimitsAsync(long orgId, CancellationToken ct) =>
        _db.ApprovalLimits.AsNoTracking()
            .Where(l => l.OrganizationId == orgId)
            .Select(l => new ApprovalLimitDto
            {
                UserId = l.UserId,
                UserName = _db.Users.Where(u => u.Id == l.UserId).Select(u => u.FullName).FirstOrDefault() ?? "",
                Limit = l.LimitAmount,
                UpdatedAt = l.UpdatedAt
            })
            .OrderBy(l => l.UserName)
            .ToListAsync(ct);

    public Task<ApprovalLimit?> GetLimitAsync(long userId, CancellationToken ct) =>
        _db.ApprovalLimits.FirstOrDefaultAsync(l => l.UserId == userId, ct);

    public async Task<decimal?> LimitAmountAsync(long userId, CancellationToken ct) =>
        await _db.ApprovalLimits.AsNoTracking()
            .Where(l => l.UserId == userId)
            .Select(l => (decimal?)l.LimitAmount)
            .FirstOrDefaultAsync(ct);

    public Task<UserLite?> GetUserAsync(long orgId, long userId, CancellationToken ct) =>
        _db.Users.AsNoTracking()
            .Where(u => u.Id == userId && u.OrganizationId == orgId)
            .Select(u => new UserLite(u.Id, u.FullName, u.IsActive))
            .FirstOrDefaultAsync(ct);

    public void AddLimit(ApprovalLimit limit) => _db.ApprovalLimits.Add(limit);
    public void RemoveLimit(ApprovalLimit limit) => _db.ApprovalLimits.Remove(limit);

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}