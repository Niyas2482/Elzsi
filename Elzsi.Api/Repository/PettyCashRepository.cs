using Elzsi.Api.Data;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Microsoft.EntityFrameworkCore;

namespace Elzsi.Api.Repository;

public class PettyCashRepository : IPettyCashRepository
{
    private readonly AppDbContext _db;
    public PettyCashRepository(AppDbContext db) => _db = db;

    private IQueryable<PettyCashAccount> Scoped(DataScope scope)
    {
        var ids = scope.ProjectIds;
        return _db.PettyCashAccounts
            .Where(a => a.OrganizationId == scope.OrganizationId && ids.Contains(a.ProjectId));
    }

    private IQueryable<PettyCashAccountDto> ToDtos(IQueryable<PettyCashAccount> q) =>
        q.Select(a => new PettyCashAccountDto
        {
            Id = a.Id,
            AccountNumber = a.AccountNumber,
            Name = a.Name,
            ProjectId = a.ProjectId,
            ProjectCode = a.Project.ProjectCode,
            ProjectName = a.Project.ProjectName,
            OpeningBalance = a.OpeningBalance,
            CurrentBalance = a.CurrentBalance,
            IsActive = a.IsActive,
            Notes = a.Notes,
            TxCount = a.Transactions.Count,
            CreatedAt = a.CreatedAt,
        });

    public Task<PagedResult<PettyCashAccountDto>> SearchAccountsAsync(
        DataScope scope, PettyCashAccountListQuery q, CancellationToken ct)
    {
        var query = Scoped(scope).AsNoTracking();
        if (q.ProjectId.HasValue) { var id = q.ProjectId.Value; query = query.Where(a => a.ProjectId == id); }
        if (q.IsActive.HasValue) { var v = q.IsActive.Value; query = query.Where(a => a.IsActive == v); }
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var s = q.Search.Trim();
            query = query.Where(a => a.Name.Contains(s) || a.AccountNumber.Contains(s)
                                     || a.Project.ProjectCode.Contains(s));
        }
        return ToDtos(query.OrderBy(a => a.Project.ProjectCode).ThenBy(a => a.Name)).ToPagedAsync(q, ct);
    }

    public Task<PettyCashAccountDto?> GetAccountDtoAsync(long id, DataScope scope, CancellationToken ct) =>
        ToDtos(Scoped(scope).AsNoTracking().Where(a => a.Id == id)).FirstOrDefaultAsync(ct);

    public Task<PettyCashAccount?> GetAccountEntityAsync(long id, DataScope scope, CancellationToken ct) =>
        Scoped(scope).FirstOrDefaultAsync(a => a.Id == id, ct);

    public Task<List<PettyCashTransactionDto>> GetLedgerAsync(long accountId, CancellationToken ct) =>
        _db.PettyCashTransactions.AsNoTracking()
            .Where(t => t.AccountId == accountId)
            .OrderBy(t => t.TransactionDate).ThenBy(t => t.Id)
            .Select(t => new PettyCashTransactionDto
            {
                Id = t.Id,
                TxNumber = t.TxNumber,
                TxType = t.TxType,
                TxTypeLabel = t.TxType == PettyCashTxType.Opening ? "Opening Balance"
                                : t.TxType == PettyCashTxType.Funding ? "Cash Funding"
                                : t.TxType == PettyCashTxType.Expense ? "Cash Expense"
                                : "Replenishment",
                TransactionDate = t.TransactionDate,
                Amount = t.Amount,
                SignedAmount = t.TxType == PettyCashTxType.Expense ? -t.Amount : t.Amount,
                Description = t.Description,
                ReferenceNumber = t.ReferenceNumber,
                VoucherNumber = t.VoucherNumber,
                BalanceAfter = t.BalanceAfter,
                ReplenishStatus = t.ReplenishStatus,
                ReplenishNote = t.ReplenishNote,
                DecidedByName = t.DecidedBy == null ? null
                    : _db.Users.Where(u => u.Id == t.DecidedBy).Select(u => u.FullName).FirstOrDefault(),
                DecidedAt = t.DecidedAt,
                CreatedByName = _db.Users.Where(u => u.Id == t.CreatedBy).Select(u => u.FullName).FirstOrDefault(),
                CreatedAt = t.CreatedAt,
            })
            .ToListAsync(ct);

    public Task<PettyCashTransaction?> GetTransactionAsync(long id, DataScope scope, CancellationToken ct)
    {
        var ids = scope.ProjectIds;
        return _db.PettyCashTransactions
            .FirstOrDefaultAsync(t => t.Id == id && ids.Contains(t.Account.ProjectId)
                                      && t.Account.OrganizationId == scope.OrganizationId, ct);
    }

    public void AddAccount(PettyCashAccount account) => _db.PettyCashAccounts.Add(account);
    public void AddTransaction(PettyCashTransaction tx) => _db.PettyCashTransactions.Add(tx);
    public Task SaveAsync(CancellationToken ct) => _db.SaveChangesAsync(ct);
}