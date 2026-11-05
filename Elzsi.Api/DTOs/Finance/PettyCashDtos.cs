using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Finance;

// ---- accounts ----

public class CreatePettyCashAccountDto
{
    public long ProjectId { get; set; }
    public string Name { get; set; } = "";
    public decimal OpeningBalance { get; set; }
    public string? Notes { get; set; }
}

public class UpdatePettyCashAccountDto
{
    public string Name { get; set; } = "";
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
}

public class PettyCashAccountDto
{
    public long Id { get; set; }
    public string AccountNumber { get; set; } = "";
    public string Name { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public decimal OpeningBalance { get; set; }
    public decimal CurrentBalance { get; set; }
    public bool IsActive { get; set; }
    public string? Notes { get; set; }
    public int TxCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanEdit { get; set; }
    public bool CanFund { get; set; }
    public bool CanExpense { get; set; }
    public bool CanReplenish { get; set; }
}

public class PettyCashAccountListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public bool? IsActive { get; set; }
}

// ---- transactions ----

public class AddFundingDto
{
    public DateOnly TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string? ReferenceNumber { get; set; }
}

public class AddExpenseDto
{
    public DateOnly TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string? ReferenceNumber { get; set; }
    public string? VoucherNumber { get; set; }
}

public class RequestReplenishmentDto
{
    public DateOnly TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
}

public class DecideReplenishmentDto
{
    public bool Approve { get; set; }
    public string? Note { get; set; }
}

public class PettyCashTransactionDto
{
    public long Id { get; set; }
    public string TxNumber { get; set; } = "";
    public PettyCashTxType TxType { get; set; }
    public string TxTypeLabel { get; set; } = "";
    public DateOnly TransactionDate { get; set; }
    public decimal Amount { get; set; }
    public decimal SignedAmount { get; set; }   // negative for Expense
    public string Description { get; set; } = "";
    public string? ReferenceNumber { get; set; }
    public string? VoucherNumber { get; set; }
    public decimal BalanceAfter { get; set; }
    public ReplenishmentStatus? ReplenishStatus { get; set; }
    public string? ReplenishNote { get; set; }
    public string? DecidedByName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public bool CanDecide { get; set; }
}

public class PettyCashLedgerDto
{
    public PettyCashAccountDto Account { get; set; } = null!;
    public List<PettyCashTransactionDto> Transactions { get; set; } = new();
    public decimal TotalFunded { get; set; }
    public decimal TotalSpent { get; set; }
    public decimal TotalReplenished { get; set; }
}