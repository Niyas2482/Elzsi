using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public sealed record UserLite(long Id, string FullName, bool IsActive);

// Expense categories, project budgets and approval limits.
public interface IFinanceRepository
{
    // ---- categories ----
    Task<List<ExpenseCategoryDto>> CategoriesAsync(long orgId, bool includeInactive, CancellationToken ct);
    Task<ExpenseCategory?> GetCategoryAsync(long id, long orgId, CancellationToken ct);
    Task<bool> CategoryNameExistsAsync(long orgId, string name, long? excludeId, CancellationToken ct);
    void AddCategory(ExpenseCategory category);

    // ---- budgets ----
    Task<List<BudgetCategoryDto>> BudgetRowsAsync(long orgId, long projectId, CancellationToken ct);
    Task<BudgetLine?> GetBudgetLineAsync(long projectId, long categoryId, CancellationToken ct);       // tracked, for changes
    Task<decimal?> BudgetAmountAsync(long projectId, long categoryId, CancellationToken ct);           // read only
    Task<decimal> AllocatedAsync(long projectId, long? excludeCategoryId, CancellationToken ct);
    Task<decimal> ApprovedSpendAsync(long projectId, long categoryId, long? excludeExpenseId, CancellationToken ct);
    Task<List<BudgetRevisionDto>> RevisionsAsync(long projectId, CancellationToken ct);
    void AddBudgetLine(BudgetLine line);
    void AddRevision(BudgetRevision revision);
    void SetOriginalRowVersion(BudgetLine line, byte[] rowVersion);

    // ---- approval limits ----
    Task<List<ApprovalLimitDto>> LimitsAsync(long orgId, CancellationToken ct);
    Task<ApprovalLimit?> GetLimitAsync(long userId, CancellationToken ct);
    Task<decimal?> LimitAmountAsync(long userId, CancellationToken ct);
    Task<UserLite?> GetUserAsync(long orgId, long userId, CancellationToken ct);
    void AddLimit(ApprovalLimit limit);
    void RemoveLimit(ApprovalLimit limit);

    Task SaveAsync(CancellationToken ct);
}