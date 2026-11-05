using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

public interface IExpenseService
{
    Task<PagedResult<ExpenseDto>> ListAsync(ExpenseListQuery q, CancellationToken ct);
    Task<ExpenseDto> GetAsync(long id, CancellationToken ct);
    Task<ExpenseDto> CreateAsync(CreateExpenseDto dto, CancellationToken ct);
    Task<ExpenseDto> UpdateAsync(long id, UpdateExpenseDto dto, CancellationToken ct);
    Task<ExpenseDto> SubmitAsync(long id, CancellationToken ct);
    Task<ExpenseDto> ApproveAsync(long id, ApproveExpenseDto dto, CancellationToken ct);
    Task<ExpenseDto> RejectAsync(long id, RejectExpenseDto dto, CancellationToken ct);
    Task<ExpenseDto> ReopenAsync(long id, CancellationToken ct);
    Task<ExpenseDto> CancelAsync(long id, CancelExpenseDto dto, CancellationToken ct);
    Task DiscardAsync(long id, CancellationToken ct);
}