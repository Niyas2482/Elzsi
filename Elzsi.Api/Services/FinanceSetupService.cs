using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Services;

public class FinanceSetupService : IFinanceSetupService
{
    private readonly IFinanceRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IAuditService _audit;

    public FinanceSetupService(IFinanceRepository repo, ICurrentUser user, IAuditService audit)
    {
        _repo = repo;
        _user = user;
        _audit = audit;
    }

    // ================= categories =================

    public Task<List<ExpenseCategoryDto>> CategoriesAsync(bool includeInactive, CancellationToken ct) =>
        _repo.CategoriesAsync(_user.OrganizationId, includeInactive && _user.IsAdmin, ct);

    public async Task<ExpenseCategoryDto> CreateCategoryAsync(SaveExpenseCategoryDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var name = dto.Name.Trim();

        if (await _repo.CategoryNameExistsAsync(orgId, name, null, ct))
            throw new ConflictException($"A category named '{name}' already exists.");

        var category = new ExpenseCategory { OrganizationId = orgId, Name = name };
        _repo.AddCategory(category);
        try
        {
            await _repo.SaveAsync(ct);                       // the unique index is the final guard against duplicates
        }
        catch (DbUpdateException ex) when (DbErrors.IsDuplicate(ex))
        {
            throw new ConflictException($"A category named '{name}' already exists.");
        }

        _audit.Record("ExpenseCategoryCreated", "ExpenseCategory", category.Id, null, new { category.Name });
        await _repo.SaveAsync(ct);
        return new ExpenseCategoryDto { Id = category.Id, Name = category.Name, IsActive = true, ExpenseCount = 0 };
    }

    public async Task<ExpenseCategoryDto> UpdateCategoryAsync(long id, SaveExpenseCategoryDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var category = await _repo.GetCategoryAsync(id, orgId, ct) ?? throw new NotFoundException("Category not found.");

        var name = dto.Name.Trim();
        if (await _repo.CategoryNameExistsAsync(orgId, name, id, ct))
            throw new ConflictException($"A category named '{name}' already exists.");

        var oldName = category.Name;
        category.Name = name;
        _audit.Record("ExpenseCategoryRenamed", "ExpenseCategory", id, new { Name = oldName }, new { Name = name });
        await _repo.SaveAsync(ct);
        return new ExpenseCategoryDto { Id = id, Name = name, IsActive = category.IsActive };
    }

    // Switching a category off only stops NEW use. Its history and budgets stay.
    public async Task SetCategoryActiveAsync(long id, bool active, CancellationToken ct)
    {
        var category = await _repo.GetCategoryAsync(id, _user.OrganizationId, ct) ?? throw new NotFoundException("Category not found.");
        if (category.IsActive == active) return;

        category.IsActive = active;
        _audit.Record(active ? "ExpenseCategoryActivated" : "ExpenseCategoryDeactivated", "ExpenseCategory", id);
        await _repo.SaveAsync(ct);
    }

    // ================= approval limits =================

    public Task<List<ApprovalLimitDto>> LimitsAsync(CancellationToken ct) => _repo.LimitsAsync(_user.OrganizationId, ct);

    public async Task<MyApprovalDto> MyApprovalAsync(CancellationToken ct) =>
        new() { IsAdmin = _user.IsAdmin, Limit = await _repo.LimitAmountAsync(_user.UserId, ct) };

    public async Task<ApprovalLimitDto> SetLimitAsync(long userId, SetApprovalLimitDto dto, CancellationToken ct)
    {
        var orgId = _user.OrganizationId;
        var target = await _repo.GetUserAsync(orgId, userId, ct) ?? throw new NotFoundException("User not found.");
        if (!target.IsActive) throw new BusinessRuleException($"{target.FullName} is switched off.");

        var limit = FinanceRules.Round2(dto.Limit);
        var existing = await _repo.GetLimitAsync(userId, ct);
        var now = DateTime.UtcNow;
        decimal? old = null;

        if (existing is null)
        {
            _repo.AddLimit(new ApprovalLimit { UserId = userId, OrganizationId = orgId, LimitAmount = limit, UpdatedAt = now, UpdatedBy = _user.UserId });
        }
        else
        {
            old = existing.LimitAmount;
            existing.LimitAmount = limit;
            existing.UpdatedAt = now;
            existing.UpdatedBy = _user.UserId;
        }

        _audit.Record("ApprovalLimitSet", "ApprovalLimit", userId, old is null ? null : new { Limit = old }, new { Limit = limit, target.FullName });
        await _repo.SaveAsync(ct);
        return new ApprovalLimitDto { UserId = userId, UserName = target.FullName, Limit = limit, UpdatedAt = now };
    }

    // Removing a limit that is not there is harmless.
    public async Task RemoveLimitAsync(long userId, CancellationToken ct)
    {
        var existing = await _repo.GetLimitAsync(userId, ct);
        if (existing is null) return;

        _audit.Record("ApprovalLimitRemoved", "ApprovalLimit", userId, new { Limit = existing.LimitAmount }, null);
        _repo.RemoveLimit(existing);
        await _repo.SaveAsync(ct);
    }
}