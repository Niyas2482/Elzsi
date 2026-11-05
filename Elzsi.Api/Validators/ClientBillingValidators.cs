using Elzsi.Api.DTOs.Finance;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class ClientInvoiceListQueryValidator : PagedQueryValidator<ClientInvoiceListQuery>
{
    public ClientInvoiceListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public class ClientReceiptListQueryValidator : PagedQueryValidator<ClientReceiptListQuery>
{
    public ClientReceiptListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public abstract class ClientInvoiceBodyValidator<T> : AbstractValidator<T> where T : CreateClientInvoiceDto
{
    protected ClientInvoiceBodyValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.InvoiceDate).NotEqual(default(DateOnly)).WithMessage("Invoice date is required.");
        RuleFor(x => x.InvoiceDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("An invoice cannot be dated in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("The invoice date is not valid.")
            .When(x => x.InvoiceDate != default);
        RuleFor(x => x.DueDate)
            .Must((x, d) => d!.Value >= x.InvoiceDate).WithMessage("Due date cannot be before the invoice date.")
            .When(x => x.DueDate.HasValue && x.InvoiceDate != default);
        RuleFor(x => x.Description).NotEmpty().WithMessage("Description is required.")
            .MaximumLength(500).WithMessage("Description is too long (max 500).");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be more than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Amount can have at most 2 decimal places.");
        RuleFor(x => x.TaxPercent)
            .InclusiveBetween(0m, 100m).WithMessage("Tax must be between 0 and 100.")
            .PrecisionScale(5, 2, false).WithMessage("Tax can have at most 2 decimal places.");
        RuleFor(x => x.ClientReferenceNumber)
            .MaximumLength(100).WithMessage("Client reference is too long (max 100).");
    }
}

public class CreateClientInvoiceValidator : ClientInvoiceBodyValidator<CreateClientInvoiceDto> { }

public class UpdateClientInvoiceValidator : ClientInvoiceBodyValidator<UpdateClientInvoiceDto>
{
    public UpdateClientInvoiceValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required.");
    }
}

public class CancelClientInvoiceValidator : AbstractValidator<CancelClientInvoiceDto>
{
    public CancelClientInvoiceValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}

public class CreateClientReceiptValidator : AbstractValidator<CreateClientReceiptDto>
{
    public CreateClientReceiptValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0).WithMessage("Amount must be more than zero.")
            .LessThanOrEqualTo(FinanceRules.MaxAmount).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Amount can have at most 2 decimal places.");
        RuleFor(x => x.ReceiptDate).NotEqual(default(DateOnly)).WithMessage("Receipt date is required.");
        RuleFor(x => x.ReceiptDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("Receipt date cannot be in the future.")
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("Receipt date is not valid.")
            .When(x => x.ReceiptDate != default);
        RuleFor(x => x.PaymentMode).IsInEnum().WithMessage("Choose how it was paid.");
        RuleFor(x => x.ReferenceNumber).MaximumLength(100).WithMessage("Reference is too long (max 100).");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Notes are too long (max 500).");
        RuleFor(x => x.IdempotencyKey).NotEqual(Guid.Empty).When(x => x.IdempotencyKey.HasValue)
            .WithMessage("The request key is not valid.");
    }
}

public class CancelClientReceiptValidator : AbstractValidator<CancelClientReceiptDto>
{
    public CancelClientReceiptValidator()
    {
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}