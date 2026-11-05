using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Entities;
using Elzsi.Api.Exceptions;
using Elzsi.Api.Helpers;
using Elzsi.Api.IRepository;
using Elzsi.Api.IServices;

namespace Elzsi.Api.Services;

public class PettyCashService : IPettyCashService
{
    private readonly IPettyCashRepository _repo;
    private readonly ICurrentUser _user;
    private readonly IProjectAccessService _access;
    private readonly IAuditService _audit;
    private readonly IPermissionChecker _perms;
    private readonly INumberSequenceService _numbers;

    public PettyCashService(IPettyCashRepository repo, ICurrentUser user,
        IProjectAccessService access, IAuditService audit,
        IPermissionChecker perms, INumberSequenceService numbers)
    {
        _repo = repo; _user = user; _access = access;
        _audit = audit; _perms = perms; _numbers = numbers;
    }

    private async Task RequireReadAsync(CancellationToken ct)
    { if (!await _perms.HasAsync(Permissions.PettyCashRead, ct)) throw new ForbiddenException(); }
    private async Task RequireWriteAsync(CancellationToken ct)
    { if (!await _perms.HasAsync(Permissions.PettyCashWrite, ct)) throw new ForbiddenException(); }
    private async Task RequireManageAsync(CancellationToken ct)
    { if (!await _perms.HasAsync(Permissions.PettyCashManage, ct)) throw new ForbiddenException(); }

    private static void Decorate(PettyCashAccountDto d, bool manage, bool write)
    {
        d.CanEdit = manage;
        d.CanFund = manage && d.IsActive;
        d.CanExpense = write && d.IsActive;
        d.CanReplenish = write && d.IsActive;
    }

    public async Task<PagedResult<PettyCashAccountDto>> ListAccountsAsync(
        PettyCashAccountListQuery q, CancellationToken ct)
    {
        await RequireReadAsync(ct);
        var page = await _repo.SearchAccountsAsync(_access.Scope(), q, ct);
        var manage = await _perms.HasAsync(Permissions.PettyCashManage, ct);
        var write = await _perms.HasAsync(Permissions.PettyCashWrite, ct);
        foreach (var a in page.Items) Decorate(a, manage, write);
        return page;
    }

    public async Task<PettyCashLedgerDto> GetLedgerAsync(long accountId, CancellationToken ct)
    {
        await RequireReadAsync(ct);
        var manage = await _perms.HasAsync(Permissions.PettyCashManage, ct);
        var write = await _perms.HasAsync(Permissions.PettyCashWrite, ct);

        var account = await _repo.GetAccountDtoAsync(accountId, _access.Scope(), ct)
            ?? throw new NotFoundException("Petty cash account not found.");
        Decorate(account, manage, write);

        var txs = await _repo.GetLedgerAsync(accountId, ct);
        foreach (var t in txs)
            t.CanDecide = manage && t.TxType == PettyCashTxType.Replenishment
                          && t.ReplenishStatus == ReplenishmentStatus.Requested;

        return new PettyCashLedgerDto
        {
            Account = account,
            Transactions = txs,
            TotalFunded = txs.Where(t => t.TxType == PettyCashTxType.Funding).Sum(t => t.Amount),
            TotalSpent = txs.Where(t => t.TxType == PettyCashTxType.Expense).Sum(t => t.Amount),
            TotalReplenished = txs.Where(t => t.TxType == PettyCashTxType.Replenishment
                                              && t.ReplenishStatus == ReplenishmentStatus.Approved).Sum(t => t.Amount),
        };
    }

    public async Task<PettyCashAccountDto> CreateAccountAsync(
        CreatePettyCashAccountDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var project = await _access.GetProjectAsync(dto.ProjectId, track: false, ct);
        var orgId = _user.OrganizationId;
        var number = await _numbers.NextAsync(orgId, "PC", ct);
        var opening = FinanceRules.Round2(dto.OpeningBalance);

        var account = new PettyCashAccount
        {
            OrganizationId = orgId,
            AccountNumber = $"PC-{number:D6}",
            Name = dto.Name.Trim(),
            ProjectId = project.Id,
            OpeningBalance = opening,
            CurrentBalance = opening,
            Notes = dto.Notes.ToNullIfBlank(),
            CreatedBy = _user.UserId,
        };

        if (opening > 0)
            account.Transactions.Add(new PettyCashTransaction
            {
                OrganizationId = orgId,
                TxType = PettyCashTxType.Opening,
                TransactionDate = IndiaTime.Today,
                Amount = opening,
                Description = "Opening balance",
                BalanceAfter = opening,
                CreatedBy = _user.UserId,
            });

        _repo.AddAccount(account);
        await _repo.SaveAsync(ct);

        _audit.Record("PettyCashAccountCreated", "PettyCashAccount", account.Id, null,
            new { account.AccountNumber, account.Name, Project = project.ProjectCode, opening });
        await _repo.SaveAsync(ct);

        return (await _repo.GetAccountDtoAsync(account.Id, _access.Scope(), ct))!;
    }

    public async Task<PettyCashAccountDto> UpdateAccountAsync(
        long id, UpdatePettyCashAccountDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var account = await _repo.GetAccountEntityAsync(id, _access.Scope(), ct)
            ?? throw new NotFoundException("Petty cash account not found.");

        account.Name = dto.Name.Trim();
        account.Notes = dto.Notes.ToNullIfBlank();
        account.IsActive = dto.IsActive;
        account.UpdatedAt = DateTime.UtcNow;
        account.UpdatedBy = _user.UserId;

        _audit.Record("PettyCashAccountUpdated", "PettyCashAccount", id, null,
            new { account.AccountNumber, account.Name });
        await _repo.SaveAsync(ct);
        return (await _repo.GetAccountDtoAsync(id, _access.Scope(), ct))!;
    }

    public async Task<PettyCashTransactionDto> AddFundingAsync(
        long accountId, AddFundingDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var account = await LoadActiveAsync(accountId, ct);
        var amount = FinanceRules.Round2(dto.Amount);
        var newBalance = account.CurrentBalance + amount;

        var tx = new PettyCashTransaction
        {
            OrganizationId = account.OrganizationId,
            AccountId = account.Id,
            TxType = PettyCashTxType.Funding,
            TransactionDate = dto.TransactionDate,
            Amount = amount,
            Description = dto.Description.Trim(),
            ReferenceNumber = dto.ReferenceNumber.ToNullIfBlank(),
            BalanceAfter = newBalance,
            CreatedBy = _user.UserId,
        };
        account.CurrentBalance = newBalance;
        account.UpdatedAt = DateTime.UtcNow; account.UpdatedBy = _user.UserId;
        _repo.AddTransaction(tx);
        await _repo.SaveAsync(ct);
        _audit.Record("PettyCashFunded", "PettyCashTransaction", tx.Id, null,
            new { account.AccountNumber, Amount = amount, NewBalance = newBalance });
        await _repo.SaveAsync(ct);
        return await ReloadTxAsync(tx.Id, account.Id, ct);
    }

    public async Task<PettyCashTransactionDto> AddExpenseAsync(
        long accountId, AddExpenseDto dto, CancellationToken ct)
    {
        await RequireWriteAsync(ct);
        var account = await LoadActiveAsync(accountId, ct);
        var amount = FinanceRules.Round2(dto.Amount);

        if (amount > account.CurrentBalance)
            throw new BusinessRuleException(
                $"Insufficient balance. Current balance: {account.CurrentBalance:N2}, expense: {amount:N2}.");

        var txNum = $"PCE-{await _numbers.NextAsync(account.OrganizationId, "PCE", ct):D6}";
        var newBalance = account.CurrentBalance - amount;

        var tx = new PettyCashTransaction
        {
            OrganizationId = account.OrganizationId,
            AccountId = account.Id,
            TxNumber = txNum,
            TxType = PettyCashTxType.Expense,
            TransactionDate = dto.TransactionDate,
            Amount = amount,
            Description = dto.Description.Trim(),
            ReferenceNumber = dto.ReferenceNumber.ToNullIfBlank(),
            VoucherNumber = dto.VoucherNumber.ToNullIfBlank(),
            BalanceAfter = newBalance,
            CreatedBy = _user.UserId,
        };
        account.CurrentBalance = newBalance;
        account.UpdatedAt = DateTime.UtcNow; account.UpdatedBy = _user.UserId;
        _repo.AddTransaction(tx);
        await _repo.SaveAsync(ct);
        _audit.Record("PettyCashExpense", "PettyCashTransaction", tx.Id, null,
            new { txNum, account.AccountNumber, Amount = amount, NewBalance = newBalance });
        await _repo.SaveAsync(ct);
        return await ReloadTxAsync(tx.Id, account.Id, ct);
    }

    public async Task<PettyCashTransactionDto> RequestReplenishmentAsync(
        long accountId, RequestReplenishmentDto dto, CancellationToken ct)
    {
        await RequireWriteAsync(ct);
        var account = await LoadActiveAsync(accountId, ct);
        var ledger = await _repo.GetLedgerAsync(accountId, ct);

        if (ledger.Any(t => t.TxType == PettyCashTxType.Replenishment
                            && t.ReplenishStatus == ReplenishmentStatus.Requested))
            throw new BusinessRuleException(
                "There is already a pending replenishment request on this account. Wait for the admin to decide it.");

        var amount = FinanceRules.Round2(dto.Amount);
        var tx = new PettyCashTransaction
        {
            OrganizationId = account.OrganizationId,
            AccountId = account.Id,
            TxType = PettyCashTxType.Replenishment,
            TransactionDate = dto.TransactionDate,
            Amount = amount,
            Description = dto.Description.Trim(),
            BalanceAfter = account.CurrentBalance,   // unchanged until approved
            ReplenishStatus = ReplenishmentStatus.Requested,
            CreatedBy = _user.UserId,
        };
        _repo.AddTransaction(tx);
        await _repo.SaveAsync(ct);
        _audit.Record("PettyCashReplenishRequested", "PettyCashTransaction", tx.Id, null,
            new { account.AccountNumber, Amount = amount });
        await _repo.SaveAsync(ct);
        return await ReloadTxAsync(tx.Id, account.Id, ct);
    }

    public async Task<PettyCashTransactionDto> DecideReplenishmentAsync(
        long txId, DecideReplenishmentDto dto, CancellationToken ct)
    {
        await RequireManageAsync(ct);
        var tx = await _repo.GetTransactionAsync(txId, _access.Scope(), ct)
            ?? throw new NotFoundException("Replenishment transaction not found.");
        if (tx.TxType != PettyCashTxType.Replenishment)
            throw new BusinessRuleException("This is not a replenishment transaction.");
        if (tx.ReplenishStatus != ReplenishmentStatus.Requested)
            throw new BusinessRuleException("This replenishment has already been decided.");

        var account = await _repo.GetAccountEntityAsync(tx.AccountId, _access.Scope(), ct)
            ?? throw new NotFoundException("Account not found.");

        var now = DateTime.UtcNow;
        tx.ReplenishStatus = dto.Approve ? ReplenishmentStatus.Approved : ReplenishmentStatus.Rejected;
        tx.ReplenishNote = dto.Note.ToNullIfBlank();
        tx.DecidedBy = _user.UserId;
        tx.DecidedAt = now;
        tx.UpdatedAt = now;
        tx.UpdatedBy = _user.UserId;

        if (dto.Approve)
        {
            var newBalance = account.CurrentBalance + tx.Amount;
            tx.BalanceAfter = newBalance;
            account.CurrentBalance = newBalance;
            account.UpdatedAt = now;
            account.UpdatedBy = _user.UserId;
        }

        _audit.Record(dto.Approve ? "PettyCashReplenishApproved" : "PettyCashReplenishRejected",
            "PettyCashTransaction", txId, null,
            new { account.AccountNumber, tx.Amount, Note = dto.Note });
        await _repo.SaveAsync(ct);
        return await ReloadTxAsync(txId, account.Id, ct);
    }

    // ---- private helpers ----

    private async Task<PettyCashAccount> LoadActiveAsync(long accountId, CancellationToken ct)
    {
        var account = await _repo.GetAccountEntityAsync(accountId, _access.Scope(), ct)
            ?? throw new NotFoundException("Petty cash account not found.");
        if (!account.IsActive)
            throw new BusinessRuleException("This account is inactive.");
        return account;
    }

    private async Task<PettyCashTransactionDto> ReloadTxAsync(long txId, long accountId, CancellationToken ct)
    {
        var ledger = await _repo.GetLedgerAsync(accountId, ct);
        return ledger.First(t => t.Id == txId);
    }
}