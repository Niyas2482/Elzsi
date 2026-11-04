using System.Globalization;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class ExpenseService : IExpenseService
{
    private readonly IExpenseRepository _repo;
    private readonly IFinanceRepository _finance;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public ExpenseService(IExpenseRepository repo, IFinanceRepository finance, ICurrentUser user, IProjectAccessService access,
        IAuditService audit, IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo;
        _finance = finance;
        _user = user;
        _access = access;
        _audit = audit;
        _perms = perms;
        _numbers = numbers;
    }

    private sealed record Caps(bool Request, bool Manage, bool Approve, decimal? Limit);

    private async Task<Caps> GetCapsAsync(CancellationToken ct) => new(
        await _perms.HasAsync(Permissions.FinanceRequest, ct),
        await _perms.HasAsync(Permissions.FinanceManage, ct),
        await _perms.HasAsync(Permissions.FinanceApprove, ct),
        await _finance.LimitAmountAsync(_user.UserId, ct));

    private static string Money(decimal v) => v.ToString("N2", CultureInfo.InvariantCulture);

    // Null means "may decide"; otherwise the reason the person may not.
    private string? AuthorityProblem(decimal amount, Caps caps)
    {
        if (_user.IsAdmin) return null;                                          // an admin can approve any amount
        if (!caps.Approve) return "You do not have approval rights.";
        if (caps.Limit is null) return "You have no approval limit. Ask an admin to set one.";
        if (amount > caps.Limit.Value) return $"This is above your approval limit of {Money(caps.Limit.Value)}.";
        return null;
    }

    private void Decorate(ExpenseDto d, Caps caps)
    {
        d.IsMine = d.CreatedById == _user.UserId;
        var open = !d.ProjectCompleted;
        var draft = d.Status == ExpenseStatus.Draft;

        d.CanEdit = caps.Request && d.IsMine && draft && open;
        d.CanSubmit = d.CanEdit;
        d.CanDiscard = caps.Request && d.IsMine && draft;
        d.CanReopen = caps.Request && d.IsMine && d.Status == ExpenseStatus.Rejected && open;

        if (d.Status == ExpenseStatus.Submitted && open)
        {
            d.CannotDecideReason = d.IsMine ? "You cannot approve your own expense." : AuthorityProblem(d.Amount, caps);
            d.CanDecide = d.CannotDecideReason is null;
        }
        d.CanOverride = d.CanDecide && _user.IsAdmin;

        d.CanCancel = open && ((d.Status == ExpenseStatus.Submitted && ((caps.Request && d.IsMine) || _user.IsAdmin))
                               || (d.Status == ExpenseStatus.Approved && _user.IsAdmin));
    }

    // ---------- read ----------

    public async Task<PagedResult<ExpenseDto>> ListAsync(ExpenseListQuery q, CancellationToken ct)
    {
        if (q.ProjectId.HasValue)
            await _access.GetProjectAsync(q.ProjectId.Value, track: false, ct);   // 404 if this project is not yours

        var caps = await GetCapsAsync(ct);
        var page = await _repo.SearchAsync(_access.Scope(), q, caps.Limit, ct);
        foreach (var e in page.Items) Decorate(e, caps);
        return page;
    }

    public async Task<ExpenseDto> GetAsync(long id, CancellationToken ct)
    {
        var dto = await _repo.GetDtoAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Expense not found.");
        Decorate(dto, await GetCapsAsync(ct));

        // The budget picture of the category, so an approver sees what the approval would do.
        var budget = await _finance.BudgetAmountAsync(dto.ProjectId, dto.CategoryId, ct);
        var approved = await _finance.ApprovedSpendAsync(dto.ProjectId, dto.CategoryId, dto.Id, ct);
        dto.HasBudget = budget.HasValue;
        dto.CategoryBudget = budget;
        dto.CategoryApproved = approved;
        dto.CategoryRemaining = budget - approved;
        dto.WouldExceedBudget = (dto.Status == ExpenseStatus.Draft || dto.Status == ExpenseStatus.Submitted)
                                && (!budget.HasValue || approved + dto.Amount > budget.Value);
        return dto;
    }

    // ---------- create / edit ----------

    public async Task<ExpenseDto> CreateAsync(CreateExpenseDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var orgId = _user.OrganizationId;
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);   // 404 if not allowed
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("Expenses cannot be added to a completed project.");

        await CheckCategoryAsync(orgId, dto.CategoryId, ct);
        CheckDate(dto.ExpenseDate, caps.Manage);

        var number = await _numbers.NextAsync(orgId, "EX", ct);   // saved straight away, before the expense is added

        var expense = new Expense
        {
            OrganizationId = orgId,
            ExpenseNumber = $"EX-{number:D6}",
            ProjectId = project.Id,
            CategoryId = dto.CategoryId,
            ExpenseDate = dto.ExpenseDate,
            Amount = FinanceRules.Round2(dto.Amount),
            Description = dto.Description.Trim(),
            Vendor = dto.Vendor.ToNullIfBlank(),
            PaymentMode = dto.PaymentMode,
            ReferenceNumber = dto.ReferenceNumber.ToNullIfBlank(),
            Status = ExpenseStatus.Draft,
            CreatedBy = _user.UserId
        };

        _repo.Add(expense);
        await _repo.SaveAsync(ct);

        _audit.Record("ExpenseCreated", "Expense", expense.Id, null, Snapshot(expense));
        await _repo.SaveAsync(ct);
        return await GetAsync(expense.Id, ct);
    }

    public async Task<ExpenseDto> UpdateAsync(long id, UpdateExpenseDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var expense = await LoadOwnDraftAsync(id, ct);
        await CheckCategoryAsync(expense.OrganizationId, dto.CategoryId, ct);
        CheckDate(dto.ExpenseDate, caps.Manage);
        var old = Snapshot(expense);

        // If someone else saved first, this makes the save fail with 409.
        _repo.SetOriginalRowVersion(expense, dto.RowVersion);

        expense.CategoryId = dto.CategoryId;
        expense.ExpenseDate = dto.ExpenseDate;
        expense.Amount = FinanceRules.Round2(dto.Amount);
        expense.Description = dto.Description.Trim();
        expense.Vendor = dto.Vendor.ToNullIfBlank();
        expense.PaymentMode = dto.PaymentMode;
        expense.ReferenceNumber = dto.ReferenceNumber.ToNullIfBlank();
        expense.UpdatedAt = DateTime.UtcNow;
        expense.UpdatedBy = _user.UserId;

        _audit.Record("ExpenseUpdated", "Expense", id, old, Snapshot(expense));
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // ---------- the approval cycle ----------

    public async Task<ExpenseDto> SubmitAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var expense = await LoadOwnDraftAsync(id, ct);
        await CheckCategoryAsync(expense.OrganizationId, expense.CategoryId, ct);    // the category may have been switched off since

        var now = DateTime.UtcNow;
        expense.Status = ExpenseStatus.Submitted;
        expense.SubmittedAt = now;
        expense.UpdatedAt = now;
        expense.UpdatedBy = _user.UserId;

        _audit.Record("ExpenseSubmitted", "Expense", id, null, new { expense.ExpenseNumber, expense.Amount });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ExpenseDto> ApproveAsync(long id, ApproveExpenseDto dto, CancellationToken ct)
    {
        var expense = await LoadSubmittedForDecisionAsync(id, ct);
        var note = dto.Note.ToNullIfBlank();

        // Is the category budget enough? An admin can override, with a reason.
        var category = await _finance.GetCategoryAsync(expense.CategoryId, expense.OrganizationId, ct);
        var budget = await _finance.GetBudgetLineAsync(expense.ProjectId, expense.CategoryId, ct);
        var approved = await _finance.ApprovedSpendAsync(expense.ProjectId, expense.CategoryId, expense.Id, ct);
        var name = category?.Name ?? "this category";

        string? problem = null;
        if (budget is null)
            problem = $"No budget has been set for {name} on this project.";
        else if (approved + expense.Amount > budget.Amount)
            problem = $"This would take {name} over budget: budget {Money(budget.Amount)}, already approved {Money(approved)}, " +
                      $"this expense {Money(expense.Amount)} (over by {Money(approved + expense.Amount - budget.Amount)}).";

        var overridden = false;
        if (problem is not null)
        {
            if (!dto.OverrideBudget)
                throw new BusinessRuleException(problem + (_user.IsAdmin
                    ? " Approve it with the budget override and a reason."
                    : " Only an admin can approve it with an override."));
            if (!_user.IsAdmin)
                throw new ForbiddenException("Only an admin can approve an expense that is over budget.");
            if (note is null || note.Length < 5)
                throw new BusinessRuleException("A reason of at least 5 characters is required to override the budget.");
            overridden = true;
        }

        var now = DateTime.UtcNow;
        expense.Status = ExpenseStatus.Approved;
        expense.DecidedBy = _user.UserId;
        expense.DecidedAt = now;
        expense.DecisionNote = note;
        expense.BudgetOverridden = overridden;
        expense.UpdatedAt = now;
        expense.UpdatedBy = _user.UserId;

        // Touching the budget line makes two approvals on the same category at the same moment collide: the second gets 409.
        if (budget is not null) { budget.UpdatedAt = now; budget.UpdatedBy = _user.UserId; }

        _audit.Record(overridden ? "ExpenseApprovedOverBudget" : "ExpenseApproved", "Expense", id, null,
            new { expense.ExpenseNumber, expense.Amount, Category = name, Note = note, Overridden = overridden });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ExpenseDto> RejectAsync(long id, RejectExpenseDto dto, CancellationToken ct)
    {
        var expense = await LoadSubmittedForDecisionAsync(id, ct);
        var now = DateTime.UtcNow;

        expense.Status = ExpenseStatus.Rejected;
        expense.DecidedBy = _user.UserId;
        expense.DecidedAt = now;
        expense.DecisionNote = dto.Note.Trim();
        expense.UpdatedAt = now;
        expense.UpdatedBy = _user.UserId;

        _audit.Record("ExpenseRejected", "Expense", id, null, new { expense.ExpenseNumber, Note = expense.DecisionNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    // After a rejection the author can fix the expense and send it again.
    public async Task<ExpenseDto> ReopenAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var expense = await LoadAsync(id, ct);
        if (expense.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can reopen this expense.");
        if (expense.Status != ExpenseStatus.Rejected)
            throw new BusinessRuleException($"Only a rejected expense can be reopened. This one is {expense.Status}.");
        await EnsureProjectOpenAsync(expense.ProjectId, ct);

        var oldNote = expense.DecisionNote;
        expense.Status = ExpenseStatus.Draft;
        expense.SubmittedAt = null;
        expense.DecidedBy = null;
        expense.DecidedAt = null;
        expense.DecisionNote = null;
        expense.UpdatedAt = DateTime.UtcNow;
        expense.UpdatedBy = _user.UserId;

        _audit.Record("ExpenseReopened", "Expense", id, new { RejectionNote = oldNote }, null);
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task<ExpenseDto> CancelAsync(long id, CancelExpenseDto dto, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        var expense = await LoadAsync(id, ct);
        var isAuthor = expense.CreatedBy == _user.UserId;

        var allowed = (expense.Status == ExpenseStatus.Submitted && ((caps.Request && isAuthor) || _user.IsAdmin))
                      || (expense.Status == ExpenseStatus.Approved && _user.IsAdmin);
        if (!allowed)
        {
            if (expense.Status == ExpenseStatus.Draft) throw new BusinessRuleException("A draft is discarded, not cancelled.");
            if (expense.Status is ExpenseStatus.Submitted or ExpenseStatus.Approved) throw new ForbiddenException("You cannot cancel this expense.");
            throw new BusinessRuleException($"A {expense.Status} expense cannot be cancelled.");
        }
        await EnsureProjectOpenAsync(expense.ProjectId, ct);

        var old = Snapshot(expense);
        var now = DateTime.UtcNow;
        expense.Status = ExpenseStatus.Cancelled;
        expense.DecidedBy = _user.UserId;
        expense.DecidedAt = now;
        expense.DecisionNote = dto.Reason.Trim();
        expense.UpdatedAt = now;
        expense.UpdatedBy = _user.UserId;

        _audit.Record("ExpenseCancelled", "Expense", id, old, new { Reason = expense.DecisionNote });
        await _repo.SaveAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DiscardAsync(long id, CancellationToken ct)
    {
        var caps = await GetCapsAsync(ct);
        if (!caps.Request) throw new ForbiddenException();

        var expense = await LoadAsync(id, ct);
        if (expense.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can discard this expense.");
        if (expense.Status != ExpenseStatus.Draft)
            throw new BusinessRuleException("Only a draft can be discarded. A submitted expense is kept for the record.");

        _audit.Record("ExpenseDiscarded", "Expense", id, Snapshot(expense), null);
        _repo.Remove(expense);                           // a draft has no history yet, so it is safe to remove
        await _repo.SaveAsync(ct);
    }

    // ---------- private rules ----------

    private async Task<Expense> LoadAsync(long id, CancellationToken ct) =>
        await _repo.GetEntityAsync(id, _access.Scope(), ct) ?? throw new NotFoundException("Expense not found.");

    private async Task EnsureProjectOpenAsync(long projectId, CancellationToken ct)
    {
        var project = await _access.GetProjectAsync(projectId, track: false, ct);
        if (project.Status == ProjectStatus.Completed)
            throw new BusinessRuleException("The project is completed, so its expenses cannot be changed.");
    }

    // The expense must be yours, still a draft, and its project not completed.
    private async Task<Expense> LoadOwnDraftAsync(long id, CancellationToken ct)
    {
        var expense = await LoadAsync(id, ct);
        if (expense.CreatedBy != _user.UserId) throw new ForbiddenException("Only the author can change this expense.");
        if (expense.Status != ExpenseStatus.Draft)
            throw new BusinessRuleException($"A {expense.Status} expense cannot be changed.");
        await EnsureProjectOpenAsync(expense.ProjectId, ct);
        return expense;
    }

    // Who may decide: not the author, with approval rights, inside his limit (an admin: any amount).
    private async Task<Expense> LoadSubmittedForDecisionAsync(long id, CancellationToken ct)
    {
        var expense = await LoadAsync(id, ct);                                       // 404 outside the user's projects
        if (expense.Status != ExpenseStatus.Submitted)
            throw new BusinessRuleException($"Only a submitted expense can be approved or rejected. This one is {expense.Status}.");
        if (expense.CreatedBy == _user.UserId)
            throw new ForbiddenException("You cannot approve or reject your own expense.");

        var problem = AuthorityProblem(expense.Amount, await GetCapsAsync(ct));
        if (problem is not null) throw new ForbiddenException(problem);

        await EnsureProjectOpenAsync(expense.ProjectId, ct);
        return expense;
    }

    private async Task CheckCategoryAsync(long orgId, long categoryId, CancellationToken ct)
    {
        var category = await _finance.GetCategoryAsync(categoryId, orgId, ct)
                       ?? throw new BusinessRuleException("The selected category does not exist.");
        if (!category.IsActive) throw new BusinessRuleException($"{category.Name} is switched off.");
    }

    private static void CheckDate(DateOnly date, bool canOverride)
    {
        var today = IndiaTime.Today;
        if (date > today) throw new BusinessRuleException("An expense cannot be dated in the future.");
        if (!canOverride && today.DayNumber - date.DayNumber > FinanceRules.WindowDays)
            throw new ForbiddenException($"Expenses older than {FinanceRules.WindowDays} days can only be entered by an admin.");
    }

    private static object Snapshot(Expense e) => new
    {
        e.ExpenseNumber,
        e.ProjectId,
        e.CategoryId,
        Date = e.ExpenseDate.ToString("yyyy-MM-dd"),
        e.Amount,
        e.Description,
        e.Vendor,
        Mode = e.PaymentMode.ToString(),
        e.ReferenceNumber,
        Status = e.Status.ToString()
    };
}