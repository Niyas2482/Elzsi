using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class SupplierBillListQueryValidator : PagedQueryValidator<SupplierBillListQuery>
{
    public SupplierBillListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public class SupplierPaymentListQueryValidator : PagedQueryValidator<SupplierPaymentListQuery>
{
    public SupplierPaymentListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public class SupplierBillLineInputValidator : AbstractValidator<SupplierBillLineInput>
{
    public SupplierBillLineInputValidator()
    {
        RuleFor(x => x.PurchaseOrderLineId).GreaterThan(0).WithMessage("Choose the order line.");
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be more than zero.")
            .LessThanOrEqualTo(PurchasingRules.MaxQuantity).WithMessage("Quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");
        RuleFor(x => x.UnitPrice)
            .GreaterThanOrEqualTo(0).WithMessage("The price cannot be negative.")
            .LessThanOrEqualTo(PurchasingRules.MaxPrice).WithMessage("The price is too large.")
            .PrecisionScale(18, 4, false).WithMessage("The price can have at most 4 decimal places.");
    }
}

public abstract class SupplierBillBodyValidator<T> : AbstractValidator<T> where T : SupplierBillBodyDto
{
    protected SupplierBillBodyValidator()
    {
        RuleFor(x => x.SupplierInvoiceNumber).NotEmpty().WithMessage("Enter the supplier's invoice number.")
            .MaximumLength(100).WithMessage("The invoice number is too long (max 100).");

        RuleFor(x => x.BillDate).NotEqual(default(DateOnly)).WithMessage("Bill date is required.");
        RuleFor(x => x.BillDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("A bill cannot be dated in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("The bill date is not valid.")
            .When(x => x.BillDate != default);
        RuleFor(x => x.DueDate)
            .Must((x, d) => d!.Value >= x.BillDate).WithMessage("The due date cannot be earlier than the bill date.")
            .Must((x, d) => d!.Value <= x.BillDate.AddYears(2)).WithMessage("The due date is too far away.")
            .When(x => x.DueDate.HasValue && x.BillDate != default);

        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");

        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Add at least one line.")
            .Must(l => l.Count <= BillingRules.MaxLines).WithMessage($"A bill can have at most {BillingRules.MaxLines} lines.")
            .Must(l => l.Select(i => i.PurchaseOrderLineId).Distinct().Count() == l.Count).WithMessage("An order line can appear only once.");
        RuleForEach(x => x.Lines).SetValidator(new SupplierBillLineInputValidator());
    }
}

public class CreateSupplierBillValidator : SupplierBillBodyValidator<CreateSupplierBillDto> { }

public class UpdateSupplierBillValidator : SupplierBillBodyValidator<UpdateSupplierBillDto>
{
    public UpdateSupplierBillValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class CancelSupplierBillValidator : AbstractValidator<CancelSupplierBillDto>
{
    public CancelSupplierBillValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

public class CreateSupplierPaymentValidator : AbstractValidator<CreateSupplierPaymentDto>
{
    public CreateSupplierPaymentValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("The amount must be more than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("The amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("The amount can have at most 2 decimal places.");

        RuleFor(x => x.PaymentDate).NotEqual(default(DateOnly)).WithMessage("Payment date is required.");
        RuleFor(x => x.PaymentDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("A payment cannot be dated in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("The payment date is not valid.")
            .When(x => x.PaymentDate != default);

        RuleFor(x => x.Mode).IsInEnum().WithMessage("Choose how it was paid.");
        RuleFor(x => x.ReferenceNumber).MaximumLength(100).WithMessage("The reference is too long (max 100).");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");
        RuleFor(x => x.IdempotencyKey).NotEqual(Guid.Empty).When(x => x.IdempotencyKey.HasValue)
            .WithMessage("The request key is not valid.");
    }
}

public class CancelSupplierPaymentValidator : AbstractValidator<CancelSupplierPaymentDto>
{
    public CancelSupplierPaymentValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}