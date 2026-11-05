using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;

namespace Elzsi.Api.IRepository;

public interface IPettyCashRepository
{
    Task<PagedResult<PettyCashAccountDto>> SearchAccountsAsync(DataScope scope, PettyCashAccountListQuery q, CancellationToken ct);
    Task<PettyCashAccountDto?> GetAccountDtoAsync(long id, DataScope scope, CancellationToken ct);
    Task<PettyCashAccount?> GetAccountEntityAsync(long id, DataScope scope, CancellationToken ct);
    Task<List<PettyCashTransactionDto>> GetLedgerAsync(long accountId, CancellationToken ct);
    Task<PettyCashTransaction?> GetTransactionAsync(long id, DataScope scope, CancellationToken ct);
    void AddAccount(PettyCashAccount account);
    void AddTransaction(PettyCashTransaction tx);
    Task SaveAsync(CancellationToken ct);
}