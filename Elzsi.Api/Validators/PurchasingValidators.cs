using System.Text.RegularExpressions;
using Elzsi.Api.DTOs.Purchasing;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class SupplierListQueryValidator : PagedQueryValidator<SupplierListQuery> { }
public class PurchaseRequestListQueryValidator : PagedQueryValidator<PurchaseRequestListQuery> { }

// ================= suppliers =================

public class SaveSupplierValidator : AbstractValidator<SaveSupplierDto>
{
    public SaveSupplierValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Supplier name is required.")
            .MaximumLength(200).WithMessage("Supplier name is too long (max 200).");
        RuleFor(x => x.ContactPerson).MaximumLength(150).WithMessage("Contact person is too long (max 150).");
        RuleFor(x => x.Phone).Matches(PurchasingRules.PhonePattern)
            .When(x => !string.IsNullOrWhiteSpace(x.Phone)).WithMessage("Phone must be 7 to 15 digits, optionally starting with +.");
        RuleFor(x => x.Email).EmailAddress().MaximumLength(256)
            .When(x => !string.IsNullOrWhiteSpace(x.Email)).WithMessage("Enter a valid email address.");
        RuleFor(x => x.GstNumber).Matches(PurchasingRules.GstPattern, RegexOptions.IgnoreCase)
            .When(x => !string.IsNullOrWhiteSpace(x.GstNumber)).WithMessage("Enter a valid 15-character GST number.");
        RuleFor(x => x.PanNumber).Matches(PurchasingRules.PanPattern, RegexOptions.IgnoreCase)
            .When(x => !string.IsNullOrWhiteSpace(x.PanNumber)).WithMessage("Enter a valid 10-character PAN, for example ABCDE1234F.");
        RuleFor(x => x.Address).MaximumLength(500).WithMessage("Address is too long (max 500).");
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365).WithMessage("Payment terms must be 0 to 365 days.");
    }
}

// ================= purchase requests =================

public class PurchaseRequestLineInputValidator : AbstractValidator<PurchaseRequestLineInput>
{
    public PurchaseRequestLineInputValidator()
    {
        RuleFor(x => x.MaterialId).GreaterThan(0).WithMessage("Choose a material.");
        RuleFor(x => x.Quantity)
            .GreaterThan(0).WithMessage("Quantity must be more than zero.")
            .LessThanOrEqualTo(PurchasingRules.MaxQuantity).WithMessage("Quantity is too large.")
            .PrecisionScale(18, 3, false).WithMessage("Quantity can have at most 3 decimal places.");
        RuleFor(x => x.Note).MaximumLength(300).WithMessage("The note is too long (max 300).");
    }
}

public abstract class PurchaseRequestBodyValidator<T> : AbstractValidator<T> where T : PurchaseRequestBodyDto
{
    protected PurchaseRequestBodyValidator()
    {
        RuleFor(x => x.RequiredByDate).NotEqual(default(DateOnly)).WithMessage("Required-by date is required.");
        RuleFor(x => x.RequiredByDate)
            .Must(d => d >= IndiaTime.Today).WithMessage("The required-by date cannot be in the past.")
            .Must(d => d <= IndiaTime.Today.AddYears(2)).WithMessage("The required-by date is too far away.")
            .When(x => x.RequiredByDate != default);
        RuleFor(x => x.Priority).IsInEnum().WithMessage("Choose Normal or Urgent.");
        RuleFor(x => x.Notes).MaximumLength(1000).WithMessage("Notes are too long (max 1000).");

        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Add at least one material.")
            .Must(l => l.Count <= PurchasingRules.MaxLines).WithMessage($"A request can have at most {PurchasingRules.MaxLines} lines.")
            .Must(l => l.Select(i => i.MaterialId).Distinct().Count() == l.Count).WithMessage("A material can appear only once.");
        RuleForEach(x => x.Lines).SetValidator(new PurchaseRequestLineInputValidator());
    }
}

public class CreatePurchaseRequestValidator : PurchaseRequestBodyValidator<CreatePurchaseRequestDto>
{
    public CreatePurchaseRequestValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
    }
}

public class UpdatePurchaseRequestValidator : PurchaseRequestBodyValidator<UpdatePurchaseRequestDto>
{
    public UpdatePurchaseRequestValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class DecidePurchaseRequestValidator : AbstractValidator<DecidePurchaseRequestDto>
{
    public DecidePurchaseRequestValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}

public class RejectPurchaseRequestValidator : AbstractValidator<RejectPurchaseRequestDto>
{
    public RejectPurchaseRequestValidator()
    {
        RuleFor(x => x.Note).NotEmpty().WithMessage("Say why the request is rejected.")
            .MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}

public class CancelPurchaseRequestValidator : AbstractValidator<CancelPurchaseRequestDto>
{
    public CancelPurchaseRequestValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

// ================= quotations =================

public class QuotationLineInputValidator : AbstractValidator<QuotationLineInput>
{
    public QuotationLineInputValidator()
    {
        RuleFor(x => x.PurchaseRequestLineId).GreaterThan(0).WithMessage("Choose the request line.");
        RuleFor(x => x.UnitPrice)
            .GreaterThanOrEqualTo(0).WithMessage("The price cannot be negative.")
            .LessThanOrEqualTo(PurchasingRules.MaxPrice).WithMessage("The price is too large.")
            .PrecisionScale(18, 4, false).WithMessage("The price can have at most 4 decimal places.");
        RuleFor(x => x.TaxPercent)
            .InclusiveBetween(0, 100).WithMessage("GST must be between 0 and 100.")
            .PrecisionScale(5, 2, false).WithMessage("GST can have at most 2 decimal places.");
    }
}

public abstract class QuotationBodyValidator<T> : AbstractValidator<T> where T : QuotationBodyDto
{
    protected QuotationBodyValidator()
    {
        RuleFor(x => x.QuotationDate).NotEqual(default(DateOnly)).WithMessage("Quotation date is required.");
        RuleFor(x => x.QuotationDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("The quotation date cannot be in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("The quotation date is not valid.")
            .When(x => x.QuotationDate != default);
        RuleFor(x => x.ValidUntil)
            .Must((x, v) => v!.Value >= x.QuotationDate).WithMessage("Valid-until cannot be earlier than the quotation date.")
            .When(x => x.ValidUntil.HasValue && x.QuotationDate != default);
        RuleFor(x => x.DeliveryDays).InclusiveBetween(0, 365).When(x => x.DeliveryDays.HasValue)
            .WithMessage("Delivery days must be 0 to 365.");
        RuleFor(x => x.PaymentTermsDays).InclusiveBetween(0, 365).When(x => x.PaymentTermsDays.HasValue)
            .WithMessage("Payment terms must be 0 to 365 days.");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");

        RuleFor(x => x.Lines).Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Quote at least one line.")
            .Must(l => l.Count <= PurchasingRules.MaxLines).WithMessage($"A quotation can have at most {PurchasingRules.MaxLines} lines.")
            .Must(l => l.Select(i => i.PurchaseRequestLineId).Distinct().Count() == l.Count).WithMessage("A line can be quoted only once.");
        RuleForEach(x => x.Lines).SetValidator(new QuotationLineInputValidator());
    }
}

public class CreateQuotationValidator : QuotationBodyValidator<CreateQuotationDto>
{
    public CreateQuotationValidator()
    {
        RuleFor(x => x.SupplierId).GreaterThan(0).WithMessage("Choose a supplier.");
    }
}

public class UpdateQuotationValidator : QuotationBodyValidator<UpdateQuotationDto>
{
    public UpdateQuotationValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}