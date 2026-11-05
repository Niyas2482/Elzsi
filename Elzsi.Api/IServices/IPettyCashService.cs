using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;

namespace Elzsi.Api.IServices;

public interface IPettyCashService
{
    Task<PagedResult<PettyCashAccountDto>> ListAccountsAsync(PettyCashAccountListQuery q, CancellationToken ct);
    Task<PettyCashLedgerDto> GetLedgerAsync(long accountId, CancellationToken ct);
    Task<PettyCashAccountDto> CreateAccountAsync(CreatePettyCashAccountDto dto, CancellationToken ct);
    Task<PettyCashAccountDto> UpdateAccountAsync(long id, UpdatePettyCashAccountDto dto, CancellationToken ct);
    Task<PettyCashTransactionDto> AddFundingAsync(long accountId, AddFundingDto dto, CancellationToken ct);
    Task<PettyCashTransactionDto> AddExpenseAsync(long accountId, AddExpenseDto dto, CancellationToken ct);
    Task<PettyCashTransactionDto> RequestReplenishmentAsync(long accountId, RequestReplenishmentDto dto, CancellationToken ct);
    Task<PettyCashTransactionDto> DecideReplenishmentAsync(long txId, DecideReplenishmentDto dto, CancellationToken ct);
}