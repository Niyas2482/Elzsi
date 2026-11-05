using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Finance;

// ================= categories =================

public class SaveExpenseCategoryDto
{
    public string Name { get; set; } = "";
}

public class ExpenseCategoryDto
{
    public long Id { get; set; }
    public string Name { get; set; } = "";
    public bool IsActive { get; set; }
    public int ExpenseCount { get; set; }
}

// ================= budgets =================

public class SetBudgetDto
{
    public decimal Amount { get; set; }
    public string? Reason { get; set; }                     // required when an existing budget is changed
    public byte[]? RowVersion { get; set; }                 // required when an existing budget is changed
}

public class BudgetCategoryDto
{
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public bool CategoryActive { get; set; }
    public bool HasBudget { get; set; }
    public decimal Budget { get; set; }
    public decimal Approved { get; set; }                   // approved expenses
    public decimal Pending { get; set; }                    // submitted, waiting for a decision
    public decimal Remaining { get; set; }                  // budget minus approved (negative = over budget)
    public decimal PercentUsed { get; set; }
    public byte[]? RowVersion { get; set; }
}

public class BudgetSummaryDto
{
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public decimal ApprovedBudget { get; set; }             // the project's overall approved budget
    public decimal Allocated { get; set; }                  // the sum of the category budgets
    public decimal Unallocated { get; set; }
    public decimal TotalApproved { get; set; }
    public decimal TotalPending { get; set; }
    public decimal PercentUsed { get; set; }
    public List<BudgetCategoryDto> Categories { get; set; } = new();
    public bool CanEdit { get; set; }
}

public class BudgetRevisionDto
{
    public long Id { get; set; }
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public decimal OldAmount { get; set; }
    public decimal NewAmount { get; set; }
    public string Reason { get; set; } = "";
    public string? ChangedByName { get; set; }
    public DateTime ChangedAt { get; set; }
}

// ================= approval limits =================

public class SetApprovalLimitDto
{
    public decimal Limit { get; set; }
}

public class ApprovalLimitDto
{
    public long UserId { get; set; }
    public string UserName { get; set; } = "";
    public decimal Limit { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class MyApprovalDto
{
    public bool IsAdmin { get; set; }                       // an admin can approve any amount
    public decimal? Limit { get; set; }                     // empty = no approval right
}

// ================= expenses =================

public abstract class ExpenseBodyDto
{
    public long CategoryId { get; set; }
    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string? Vendor { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }
}

public class CreateExpenseDto : ExpenseBodyDto
{
    public long ProjectId { get; set; }
}

public class UpdateExpenseDto : ExpenseBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ApproveExpenseDto
{
    public string? Note { get; set; }
    public bool OverrideBudget { get; set; }                // admin only, and needs a note
}

public class RejectExpenseDto
{
    public string Note { get; set; } = "";
}

public class CancelExpenseDto
{
    public string Reason { get; set; } = "";
}

public class ExpenseListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public long? CategoryId { get; set; }
    public ExpenseStatus? Status { get; set; }
    public bool? Mine { get; set; }
    public bool? AwaitingMe { get; set; }                   // submitted by someone else and within MY approval authority
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public class ExpenseDto
{
    public long Id { get; set; }
    public string ExpenseNumber { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public long CategoryId { get; set; }
    public string CategoryName { get; set; } = "";
    public DateOnly ExpenseDate { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = "";
    public string? Vendor { get; set; }
    public ExpensePaymentMode PaymentMode { get; set; }
    public string? ReferenceNumber { get; set; }
    public ExpenseStatus Status { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? DecidedByName { get; set; }
    public DateTime? DecidedAt { get; set; }
    public string? DecisionNote { get; set; }
    public bool BudgetOverridden { get; set; }
    public long CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // The budget picture of this expense's category (filled when ONE expense is opened).
    public bool HasBudget { get; set; }
    public decimal? CategoryBudget { get; set; }
    public decimal? CategoryApproved { get; set; }          // approved spend of the category, not counting this expense
    public decimal? CategoryRemaining { get; set; }
    public bool WouldExceedBudget { get; set; }

    // Worked out by the server for the current user, so the screens never guess.
    public bool IsMine { get; set; }
    public bool CanEdit { get; set; }
    public bool CanSubmit { get; set; }
    public bool CanDiscard { get; set; }
    public bool CanReopen { get; set; }
    public bool CanCancel { get; set; }
    public bool CanDecide { get; set; }
    public bool CanOverride { get; set; }
    public string? CannotDecideReason { get; set; }
}