using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class PettyCashAccountListQueryValidator : PagedQueryValidator<PettyCashAccountListQuery> { }

public class CreatePettyCashAccountValidator : AbstractValidator<CreatePettyCashAccountDto>
{
    public CreatePettyCashAccountValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.Name).NotEmpty().WithMessage("Account name is required.")
            .MaximumLength(200).WithMessage("Account name is too long (max 200).");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");
        RuleFor(x => x.OpeningBalance)
            .GreaterThanOrEqualTo(0).WithMessage("Opening balance cannot be negative.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("Opening balance is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Opening balance can have at most 2 decimal places.");
    }
}

public class UpdatePettyCashAccountValidator : AbstractValidator<UpdatePettyCashAccountDto>
{
    public UpdatePettyCashAccountValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Account name is required.")
            .MaximumLength(200).WithMessage("Account name is too long (max 200).");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");
    }
}

public class AddFundingValidator : AbstractValidator<AddFundingDto>
{
    public AddFundingValidator()
    {
        RuleFor(x => x.TransactionDate).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        RuleFor(x => x.TransactionDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("Date cannot be in the future.")
            .When(x => x.TransactionDate != default);
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be greater than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Amount can have at most 2 decimal places.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Description is required.")
            .MaximumLength(500).WithMessage("Description is too long (max 500).");
        RuleFor(x => x.ReferenceNumber).MaximumLength(100).WithMessage("Reference is too long (max 100).");
    }
}

public class AddExpenseValidator : AbstractValidator<AddExpenseDto>
{
    public AddExpenseValidator()
    {
        RuleFor(x => x.TransactionDate).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        RuleFor(x => x.TransactionDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("Date cannot be in the future.")
            .When(x => x.TransactionDate != default);
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be greater than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Amount can have at most 2 decimal places.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Description is required.")
            .MaximumLength(500).WithMessage("Description is too long (max 500).");
        RuleFor(x => x.ReferenceNumber).MaximumLength(100).WithMessage("Reference is too long (max 100).");
        RuleFor(x => x.VoucherNumber).MaximumLength(100).WithMessage("Voucher number is too long (max 100).");
    }
}

public class RequestReplenishmentValidator : AbstractValidator<RequestReplenishmentDto>
{
    public RequestReplenishmentValidator()
    {
        RuleFor(x => x.TransactionDate).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        RuleFor(x => x.TransactionDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("Date cannot be in the future.")
            .When(x => x.TransactionDate != default);
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be greater than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Amount can have at most 2 decimal places.");
        RuleFor(x => x.Description).NotEmpty().WithMessage("Description is required.")
            .MaximumLength(500).WithMessage("Description is too long (max 500).");
    }
}

public class DecideReplenishmentValidator : AbstractValidator<DecideReplenishmentDto>
{
    public DecideReplenishmentValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("Note is too long (max 500).");
        RuleFor(x => x.Note).NotEmpty().When(x => !x.Approve)
            .WithMessage("Give a reason when rejecting a replenishment request.");
    }
}