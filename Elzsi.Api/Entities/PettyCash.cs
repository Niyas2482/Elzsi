namespace Elzsi.Api.Entities;

public enum PettyCashTxType : byte
{
    Opening = 0,   // the first entry, created with the account
    Funding = 1,   // admin tops up the float
    Expense = 2,   // cash spent (manager records)
    Replenishment = 3,  // admin refills after a spend cycle
}

public enum ReplenishmentStatus : byte
{
    Requested = 0,
    Approved = 1,
    Rejected = 2,
}

// One float per project. A project can have multiple accounts (e.g. one per site).
public class PettyCashAccount
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string AccountNumber { get; set; } = "";   // PC-000001
    public string Name { get; set; } = "";   // "Site A daily cash"
    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public decimal OpeningBalance { get; set; }
    public decimal CurrentBalance { get; set; }   // kept in sync: opening + fundings − expenses + replenishments
    public bool IsActive { get; set; } = true;

    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public List<PettyCashTransaction> Transactions { get; set; } = new();
}

// Every money movement on an account is a row here.
public class PettyCashTransaction
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public long AccountId { get; set; }
    public PettyCashAccount Account { get; set; } = null!;

    public string TxNumber { get; set; } = "";  // PCE-000001 for expenses, else blank
    public PettyCashTxType TxType { get; set; }

    public DateOnly TransactionDate { get; set; }
    public decimal Amount { get; set; }   // always positive; sign is inferred from TxType
    public string Description { get; set; } = "";
    public string? ReferenceNumber { get; set; }
    public string? VoucherNumber { get; set; }

    // Replenishment workflow (only for TxType == Replenishment)
    public ReplenishmentStatus? ReplenishStatus { get; set; }
    public string? ReplenishNote { get; set; }
    public long? DecidedBy { get; set; }
    public DateTime? DecidedAt { get; set; }

    // Running balance after this transaction
    public decimal BalanceAfter { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }
}