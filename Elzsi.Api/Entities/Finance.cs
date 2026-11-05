using System.ComponentModel.DataAnnotations.Schema;

namespace Elzsi.Api.Entities;

public enum ExpenseStatus : byte { Draft = 0, Submitted = 1, Approved = 2, Rejected = 3, Cancelled = 4 }

public enum ExpensePaymentMode : byte { Cash = 0, Bank = 1, Upi = 2, Cheque = 3, Card = 4 }

public class ExpenseCategory
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string Name { get; set; } = "";
    public bool IsActive { get; set; } = true;
}

// The budget of ONE category on ONE project. The sum of a project's lines cannot exceed its approved budget.
public class BudgetLine
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;

    public decimal Amount { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }
    public DateTime? UpdatedAt { get; set; }               // also touched when an expense is approved, so two approvals collide
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// Every budget change is recorded here. Only ever added, never edited or deleted.
public class BudgetRevision
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;

    public decimal OldAmount { get; set; }
    public decimal NewAmount { get; set; }
    public string Reason { get; set; } = "";
    public long ChangedBy { get; set; }
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

public class Expense
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public string ExpenseNumber { get; set; } = "";         // generated, e.g. EX-000001

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public long CategoryId { get; set; }
    public ExpenseCategory Category { get; set; } = null!;

    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string? Vendor { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }            // the bill or receipt number

    public ExpenseStatus Status { get; set; } = ExpenseStatus.Draft;
    public DateTime? SubmittedAt { get; set; }
    public long? DecidedBy { get; set; }                    // who approved, rejected or cancelled
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public bool BudgetOverridden { get; set; }              // approved over budget by an admin

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }                     // the author
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// One row per person who may approve. No row means no approval right. Admins need no row (any amount).
public class ApprovalLimit
{
    // The key IS the user id. It must never be auto-numbered, or no limit can be saved for a given user.
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public long UserId { get; set; }

    public long OrganizationId { get; set; }
    public decimal LimitAmount { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public long UpdatedBy { get; set; }
}