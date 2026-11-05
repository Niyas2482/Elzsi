using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

public interface IFinanceSetupService
{
    Task<List<ExpenseCategoryDto>> CategoriesAsync(bool includeInactive, CancellationToken ct);
    Task<ExpenseCategoryDto> CreateCategoryAsync(SaveExpenseCategoryDto dto, CancellationToken ct);
    Task<ExpenseCategoryDto> UpdateCategoryAsync(long id, SaveExpenseCategoryDto dto, CancellationToken ct);
    Task SetCategoryActiveAsync(long id, bool active, CancellationToken ct);

    Task<List<ApprovalLimitDto>> LimitsAsync(CancellationToken ct);
    Task<MyApprovalDto> MyApprovalAsync(CancellationToken ct);
    Task<ApprovalLimitDto> SetLimitAsync(long userId, SetApprovalLimitDto dto, CancellationToken ct);
    Task RemoveLimitAsync(long userId, CancellationToken ct);
}