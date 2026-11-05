using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class ExpenseRepository : IExpenseRepository
{
    private readonly AppDbContext _db;

    public ExpenseRepository(AppDbContext db) => _db = db;

    // An expense belongs to a project, so the project scope decides what each user sees.
    private IQueryable<Expense> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.Expenses.Where(e => e.OrganizationId == scope.OrganizationId && ids.Contains(e.ProjectId));
    }

    private IQueryable<ExpenseDto> ToDtos(IQueryable<Expense> query) =>
        query.Select(e => new ExpenseDto
        {
            Id = e.Id,
            ExpenseNumber = e.ExpenseNumber,
            ProjectId = e.ProjectId,
            ProjectCode = e.Project.ProjectCode,
            ProjectName = e.Project.ProjectName,
            ProjectCompleted = e.Project.Status == ProjectStatus.Completed,
            CategoryId = e.CategoryId,
            CategoryName = e.Category.Name,
            ExpenseDate = e.ExpenseDate,
            Amount = e.Amount,
            Description = e.Description,
            Vendor = e.Vendor,
            PaymentMode = e.PaymentMode,
            ReferenceNumber = e.ReferenceNumber,
            Status = e.Status,
            SubmittedAt = e.SubmittedAt,
            DecidedByName = e.DecidedBy == null ? null
                : _db.Users.Where(u => u.Id == e.DecidedBy).Select(u => u.FullName).FirstOrDefault(),
            DecidedAt = e.DecidedAt,
            DecisionNote = e.DecisionNote,
            BudgetOverridden = e.BudgetOverridden,
            CreatedById = e.CreatedBy,
            CreatedByName = _db.Users.Where(u => u.Id == e.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
            CreatedAt = e.CreatedAt,
            RowVersion = e.RowVersion
        });

    public async Task<PagedResult<ExpenseDto>> SearchAsync(DataScope scope, ExpenseListQuery q, decimal? myLimit, CancellationToken ct)
    {
        var userId = scope.UserId;
        var query = Scoped(scope).AsNoTracking();

        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(e => e.ProjectId == id); }
        if (q.CategoryId.HasValue) { var id = q.CategoryId.Value; query = query.Where(e => e.CategoryId == id); }
        if (q.Status.HasValue) { var s = q.Status.Value; query = query.Where(e => e.Status == s); }
        if (q.Mine == true) query = query.Where(e => e.CreatedBy == userId);
        if (q.From.HasValue) { var f = q.From.Value; query = query.Where(e => e.ExpenseDate >= f); }
        if (q.To.HasValue) { var t = q.To.Value; query = query.Where(e => e.ExpenseDate <= t); }

        // Waiting for ME: submitted by someone else, and inside my approval authority.
        if (q.AwaitingMe == true)
        {
            var isAdmin = scope.IsAdmin;
            var hasLimit = myLimit.HasValue;
            var limit = myLimit ?? 0m;
            query = query.Where(e => e.Status == ExpenseStatus.Submitted && e.CreatedBy != userId
                                     && (isAdmin || (hasLimit && e.Amount <= limit)));
        }

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(e => e.ExpenseNumber.Contains(s) || e.Description.Contains(s) ||
                                     (e.Vendor != null && e.Vendor.Contains(s)) ||
                                     (e.ReferenceNumber != null && e.ReferenceNumber.Contains(s)) ||
                                     e.Project.ProjectCode.Contains(s));
        }

        IOrderedQueryable<Expense> ordered = (q.SortBy?.ToLowerInvariant(), q.Descending) switch
        {
            ("date", false) => query.OrderBy(e => e.ExpenseDate),
            ("date", true) => query.OrderByDescending(e => e.ExpenseDate),
            ("amount", false) => query.OrderBy(e => e.Amount),
            ("amount", true) => query.OrderByDescending(e => e.Amount),
            ("number", false) => query.OrderBy(e => e.ExpenseNumber),
            ("number", true) => query.OrderByDescending(e => e.ExpenseNumber),
            ("project", false) => query.OrderBy(e => e.Project.ProjectCode),
            ("project", true) => query.OrderByDescending(e => e.Project.ProjectCode),
            ("status", false) => query.OrderBy(e => e.Status),
            ("status", true) => query.OrderByDescending(e => e.Status),
            ("created", false) => query.OrderBy(e => e.CreatedAt),
            _ => query.OrderByDescending(e => e.ExpenseDate)
        };

        return await ToDtos(ordered.ThenByDescending(e => e.Id)).ToPagedAsync(q, ct);
    }

    public Task<ExpenseDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(e => e.Id == id)).FirstOrDefaultAsync(ct);

    public Task<Expense?> GetEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(e => e.Id == id, ct);

    public void Add(Expense expense) => _db.Expenses.Add(expense);
    public void Remove(Expense expense) => _db.Expenses.Remove(expense);

    public void SetOriginalRowVersion(Expense expense, byte[] rowVersion) =>
        _db.Entry(expense).Property(e => e.RowVersion).OriginalValue = rowVersion;

    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}