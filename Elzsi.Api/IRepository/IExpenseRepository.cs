using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IExpenseRepository
{
    // All reads are scoped to the user's projects.
    Task<PagedResult<ExpenseDto>> SearchAsync(DataScope scope, ExpenseListQuery q, decimal? myLimit, CancellationToken ct);
    Task<ExpenseDto?> GetDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<Expense?> GetEntityAsync(long id, DataScope scope, CancellationToken ct);

    void Add(Expense expense);
    void Remove(Expense expense);
    void SetOriginalRowVersion(Expense expense, byte[] rowVersion);
    Task SaveAsync(CancellationToken ct);
}