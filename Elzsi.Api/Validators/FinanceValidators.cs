using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class ExpenseListQueryValidator : PagedQueryValidator<ExpenseListQuery>
{
    public ExpenseListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public class SaveExpenseCategoryValidator : AbstractValidator<SaveExpenseCategoryDto>
{
    public SaveExpenseCategoryValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Category name is required.")
            .MaximumLength(100).WithMessage("Category name is too long (max 100).");
    }
}

public class SetBudgetValidator : AbstractValidator<SetBudgetDto>
{
    public SetBudgetValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThanOrEqualTo(0).WithMessage("The budget cannot be negative.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("The budget is too large.")
            .PrecisionScale(18, 2, false).WithMessage("The budget can have at most 2 decimal places.");
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

public class SetApprovalLimitValidator : AbstractValidator<SetApprovalLimitDto>
{
    public SetApprovalLimitValidator()
    {
        RuleFor(x => x.Limit)
            .GreaterThan(0).WithMessage("The limit must be more than zero. Remove the limit to take the approval right away.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("The limit is too large.")
            .PrecisionScale(18, 2, false).WithMessage("The limit can have at most 2 decimal places.");
    }
}

public abstract class ExpenseBodyValidator<T> : AbstractValidator<T> where T : ExpenseBodyDto
{
    protected ExpenseBodyValidator()
    {
        RuleFor(x => x.CategoryId).GreaterThan(0).WithMessage("Choose a category.");

        RuleFor(x => x.ExpenseDate).NotEqual(default(DateOnly)).WithMessage("Expense date is required.");
        RuleFor(x => x.ExpenseDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("An expense cannot be dated in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("The expense date is not valid.")
            .When(x => x.ExpenseDate != default);

        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("The amount must be more than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("The amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("The amount can have at most 2 decimal places.");

        RuleFor(x => x.Description).NotEmpty().WithMessage("Describe the expense.")
            .MaximumLength(500).WithMessage("The description is too long (max 500).");
        RuleFor(x => x.Vendor).MaximumLength(200).WithMessage("The vendor is too long (max 200).");
        RuleFor(x => x.PaymentMode).IsInEnum().WithMessage("Choose how it was paid.");
        RuleFor(x => x.ReferenceNumber).MaximumLength(100).WithMessage("The reference is too long (max 100).");
    }
}

public class CreateExpenseValidator : ExpenseBodyValidator<CreateExpenseDto>
{
    public CreateExpenseValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
    }
}

public class UpdateExpenseValidator : ExpenseBodyValidator<UpdateExpenseDto>
{
    public UpdateExpenseValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ApproveExpenseValidator : AbstractValidator<ApproveExpenseDto>
{
    public ApproveExpenseValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}

public class RejectExpenseValidator : AbstractValidator<RejectExpenseDto>
{
    public RejectExpenseValidator()
    {
        RuleFor(x => x.Note).NotEmpty().WithMessage("Say why the expense is rejected.")
            .MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}

public class CancelExpenseValidator : AbstractValidator<CancelExpenseDto>
{
    public CancelExpenseValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}