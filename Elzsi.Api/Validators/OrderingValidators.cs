using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class PurchaseOrderListQueryValidator : PagedQueryValidator<PurchaseOrderListQuery> { }

public class GoodsReceiptListQueryValidator : PagedQueryValidator<GoodsReceiptListQuery>
{
    public GoodsReceiptListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

// ================= purchase orders =================

public class PurchaseOrderLineInputValidator : AbstractValidator<PurchaseOrderLineInput>
{
    public PurchaseOrderLineInputValidator()
    {
        RuleFor(x => x.PurchaseRequestLineId).GreaterThan(0).WithMessage("Choose the request line.");
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be more than zero.")
            .LessThanOrEqualTo(PurchasingRules.MaxQuantity).WithMessage("Quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");

        RuleFor(x => x.UnitPrice)
            .GreaterThanOrEqualTo(0m).WithMessage("The price cannot be negative.")
            .LessThanOrEqualTo(PurchasingRules.MaxPrice).WithMessage("The price is too large.")
            .PrecisionScale(18, 4, false).WithMessage("The price can have at most 4 decimal places.")
            .When(x => x.UnitPrice.HasValue);
        RuleFor(x => x.TaxPercent)
            .InclusiveBetween(0m, 100m).WithMessage("GST must be between 0 and 100.")
            .PrecisionScale(5, 2, false).WithMessage("GST can have at most 2 decimal places.")
            .When(x => x.TaxPercent.HasValue);
    }
}

public abstract class PurchaseOrderBodyValidator<T> : AbstractValidator<T> where T : PurchaseOrderBodyDto
{
    protected PurchaseOrderBodyValidator()
    {
        RuleFor(x => x.ExpectedDeliveryDate)
            .Must(d => d!.Value >= IndiaTime.Today).WithMessage("The expected delivery date cannot be in the past.")
            .Must(d => d!.Value <= IndiaTime.Today.AddYears(2)).WithMessage("The expected delivery date is too far away.")
            .When(x => x.ExpectedDeliveryDate.HasValue);
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365).WithMessage("Payment terms must be 0 to 365 days.");
        RuleFor(x => x.Notes).MaximumLength(1000).WithMessage("Notes are too long (max 1000).");

        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Add at least one line.")
            .Must(l => l.Count <= PurchasingRules.MaxLines).WithMessage($"An order can have at most {PurchasingRules.MaxLines} lines.")
            .Must(l => l.Select(i => i.PurchaseRequestLineId).Distinct().Count() == l.Count).WithMessage("A request line can appear only once.");
        RuleForEach(x => x.Lines).SetValidator(new PurchaseOrderLineInputValidator());
    }
}

public class CreatePurchaseOrderValidator : PurchaseOrderBodyValidator<CreatePurchaseOrderDto>
{
    public CreatePurchaseOrderValidator()
    {
        RuleFor(x => x.SupplierId).GreaterThan(0).WithMessage("Choose a supplier.");
        RuleFor(x => x.QuotationId).GreaterThan(0).When(x => x.QuotationId.HasValue).WithMessage("The quotation is not valid.");

        // Without a quotation the prices must be typed in.
        RuleFor(x => x).Custom((x, ctx) =>
        {
            if (x.QuotationId.HasValue || x.Lines is null) return;
            for (var i = 0; i < x.Lines.Count; i++)
            {
                if (x.Lines[i].UnitPrice is null) ctx.AddFailure($"Lines[{i}].UnitPrice", "Enter the price.");
                if (x.Lines[i].TaxPercent is null) ctx.AddFailure($"Lines[{i}].TaxPercent", "Enter the GST percentage.");
            }
        });
    }
}

public class UpdatePurchaseOrderValidator : PurchaseOrderBodyValidator<UpdatePurchaseOrderDto>
{
    public UpdatePurchaseOrderValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");

        RuleFor(x => x).Custom((x, ctx) =>
        {
            if (x.Lines is null) return;
            for (var i = 0; i < x.Lines.Count; i++)
            {
                if (x.Lines[i].UnitPrice is null) ctx.AddFailure($"Lines[{i}].UnitPrice", "Enter the price.");
                if (x.Lines[i].TaxPercent is null) ctx.AddFailure($"Lines[{i}].TaxPercent", "Enter the GST percentage.");
            }
        });
    }
}

public class ClosePurchaseOrderValidator : AbstractValidator<ClosePurchaseOrderDto>
{
    public ClosePurchaseOrderValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

public class CancelPurchaseOrderValidator : AbstractValidator<CancelPurchaseOrderDto>
{
    public CancelPurchaseOrderValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

// ================= goods receipts =================

public class GoodsReceiptLineInputValidator : AbstractValidator<GoodsReceiptLineInput>
{
    public GoodsReceiptLineInputValidator()
    {
        RuleFor(x => x.PurchaseOrderLineId).GreaterThan(0).WithMessage("Choose the order line.");
        RuleFor(x => x.AcceptedQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("The accepted quantity cannot be negative.")
            .LessThanOrEqualTo(PurchasingRules.MaxQuantity).WithMessage("The accepted quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");
        RuleFor(x => x.RejectedQuantity)
            .GreaterThanOrEqualTo(0).WithMessage("The rejected quantity cannot be negative.")
            .LessThanOrEqualTo(PurchasingRules.MaxQuantity).WithMessage("The rejected quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");
        RuleFor(x => x).Must(x => x.AcceptedQuantity + x.RejectedQuantity > 0)
            .WithName("Quantity").WithMessage("Enter an accepted or a rejected quantity, or remove the line.");
        RuleFor(x => x.RejectionReason).NotEmpty().When(x => x.RejectedQuantity > 0)
            .WithMessage("Say why the goods were rejected.");
        RuleFor(x => x.RejectionReason).MaximumLength(300).WithMessage("The reason is too long (max 300).");
    }
}

public class CreateGoodsReceiptValidator : AbstractValidator<CreateGoodsReceiptDto>
{
    public CreateGoodsReceiptValidator()
    {
        RuleFor(x => x.LocationId).GreaterThan(0).WithMessage("Choose the store the goods went into.");
        RuleFor(x => x.ReceiptDate).NotEqual(default(DateOnly)).WithMessage("Receipt date is required.");
        RuleFor(x => x.ReceiptDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("The receipt date cannot be in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("The receipt date is not valid.")
            .When(x => x.ReceiptDate != default);
        RuleFor(x => x.DeliveryNoteNumber).MaximumLength(100).WithMessage("The delivery note number is too long (max 100).");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");
        RuleFor(x => x.IdempotencyKey).NotEqual(Guid.Empty).When(x => x.IdempotencyKey.HasValue)
            .WithMessage("The request key is not valid.");

        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Add at least one line.")
            .Must(l => l.Count <= PurchasingRules.MaxLines).WithMessage($"A receipt can have at most {PurchasingRules.MaxLines} lines.")
            .Must(l => l.Select(i => i.PurchaseOrderLineId).Distinct().Count() == l.Count).WithMessage("An order line can appear only once.");
        RuleForEach(x => x.Lines).SetValidator(new GoodsReceiptLineInputValidator());
    }
}

public class CancelGoodsReceiptValidator : AbstractValidator<CancelGoodsReceiptDto>
{
    public CancelGoodsReceiptValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(400).WithMessage("The reason is too long (max 400).");
    }
}