using System.Globalization;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class BudgetService : IBudgetService
{
    private readonly IFinanceRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;

    public BudgetService(IFinanceRepository repo, ICurrentUser user, IProjectAccessService access, IAuditService audit, IPermissionChecker perms)
    {
        _repo = repo;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
    }

    private static string Money(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    // ---------- read ----------

    public async Task<BudgetSummaryDto> GetAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);   // 404 if this project is not yours
        return await BuildAsync(project, ct);
    }

    public async Task<List<BudgetRevisionDto>> RevisionsAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);
        return await _repo.RevisionsAsync(project.Id, ct);
    }

    private async Task<BudgetSummaryDto> BuildAsync(Project project, CancellationToken ct)
    {
        var rows = await _repo.BudgetRowsAsync(_user.OrganizationId, project.Id, ct);
        foreach (var r in rows)
        {
            r.Remaining = r.Budget - r.Approved;                       // negative means over budget
            r.PercentUsed = r.Budget > 0 ? Math.Round(r.Approved / r.Budget * 100m, 1) : 0m;
        }

        var allocated = rows.Sum(r => r.Budget);
        var approved = rows.Sum(r => r.Approved);
        var manage = await _perms.HasAsync(Permissions.FinanceManage, ct);

        return new BudgetSummaryDto
        {
            ProjectId = project.Id,
            ProjectCode = project.ProjectCode,
            ProjectName = project.ProjectName,
            ProjectCompleted = project.Status == ProjectStatus.Completed,
            ApprovedBudget = project.ApprovedBudget,
            Allocated = allocated,
            Unallocated = project.ApprovedBudget - allocated,
            TotalApproved = approved,
            TotalPending = rows.Sum(r => r.Pending),
            PercentUsed = project.ApprovedBudget > 0 ? Math.Round(approved / project.ApprovedBudget * 100m, 1) : 0m,
            Categories = rows,
            CanEdit = manage && project.Status != ProjectStatus.Completed
        };
    }

    // ---------- set a category budget ----------

    public async Task<BudgetSummaryDto> SetAsync(long projectId, long categoryId, SetBudgetDto dto, CancellationToken ct)
    {
        if (!await _perms.HasAsync(Permissions.FinanceManage, ct)) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var project = await _access.GetProjectAsync(projectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its budget cannot be changed.");

        var category = await _repo.GetCategoryAsync(categoryId, orgId, ct) ?? throw new NotFoundException("Category not found.");
        var amount = FinanceRules.Round2(dto.Amount);
        var reason = dto.Reason.ToNullIfBlank();

        // A budget can never be less than what is already approved.
        var approvedSpend = await _repo.ApprovedSpendAsync(project.Id, categoryId, null, ct);
        if (amount < approvedSpend)
            throw new BusinessRuleException($"The budget cannot be less than what is already approved for {category.Name} ({Money(approvedSpend)}).");

        // All the category budgets together cannot be more than the approved budget of the project.
        var others = await _repo.AllocatedAsync(project.Id, categoryId, ct);
        if (others + amount > project.ApprovedBudget)
            throw new BusinessRuleException(
                $"The category budgets would add up to {Money(others + amount)}, which is more than the approved budget of the project ({Money(project.ApprovedBudget)}). " +
                "Lower this budget, or raise the project's approved budget first.");

        var line = await _repo.GetBudgetLineAsync(project.Id, categoryId, ct);
        var now = DateTime.UtcNow;

        if (line is null)
        {
            if (!category.IsActive) throw new BusinessRuleException($"{category.Name} is switched off.");
            if (amount <= 0) throw new BusinessRuleException("Enter a budget above zero for a new category.");

            _repo.AddBudgetLine(new BudgetLine { OrganizationId = orgId, ProjectId = project.Id, CategoryId = categoryId, Amount = amount, CreatedBy = _user.UserId });
            _repo.AddRevision(new BudgetRevision
            {
                OrganizationId = orgId,
                ProjectId = project.Id,
                CategoryId = categoryId,
                OldAmount = 0m,
                NewAmount = amount,
                Reason = reason ?? "Initial budget",
                ChangedBy = _user.UserId,
                ChangedAt = now
            });
            _audit.Record("BudgetSet", "BudgetLine", project.Id, null, new { project.ProjectCode, Category = category.Name, Amount = amount });
        }
        else
        {
            if (dto.RowVersion is null || dto.RowVersion.Length == 0)
                throw new BusinessRuleException("This category already has a budget. Reload the budget and try again.");
            if (amount == line.Amount)
                throw new BusinessRuleException("The budget is already that amount.");
            if (reason is null || reason.Length < 5)
                throw new BusinessRuleException("Give a reason of at least 5 characters for changing a budget.");

            // If someone else saved first, this makes the save fail with 409.
            _repo.SetOriginalRowVersion(line, dto.RowVersion);

            var old = line.Amount;
            line.Amount = amount;
            line.UpdatedAt = now;
            line.UpdatedBy = _user.UserId;

            _repo.AddRevision(new BudgetRevision
            {
                OrganizationId = orgId,
                ProjectId = project.Id,
                CategoryId = categoryId,
                OldAmount = old,
                NewAmount = amount,
                Reason = reason,
                ChangedBy = _user.UserId,
                ChangedAt = now
            });
            _audit.Record("BudgetChanged", "BudgetLine", line.Id, new { project.ProjectCode, Category = category.Name, Amount = old },
                new { Amount = amount, Reason = reason });
        }

        await _repo.SaveAsync(ct);
        return await BuildAsync(project, ct);
    }
}