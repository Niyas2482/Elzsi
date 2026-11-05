using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

public interface IBudgetService
{
    Task<BudgetSummaryDto> GetAsync(long projectId, CancellationToken ct);
    Task<BudgetSummaryDto> SetAsync(long projectId, long categoryId, SetBudgetDto dto, CancellationToken ct);
    Task<List<BudgetRevisionDto>> RevisionsAsync(long projectId, CancellationToken ct);
}