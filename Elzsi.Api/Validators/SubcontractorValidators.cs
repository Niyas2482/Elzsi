using System.Text.RegularExpressions;
using Elzsi.Api.DTOs.Subcontractors;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class SubcontractorListQueryValidator : PagedQueryValidator<SubcontractorListQuery> { }
public class ContractListQueryValidator : PagedQueryValidator<ContractListQuery> { }

public class SaveSubcontractorValidator : AbstractValidator<SaveSubcontractorDto>
{
    private const string PanPattern = @"^[A-Z]{5}[0-9]{4}[A-Z]$";

    public SaveSubcontractorValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Company name is required.")
            .MaximumLength(200).WithMessage("Company name is too long (max 200).");

        RuleFor(x => x.ContactPerson).MaximumLength(150).WithMessage("Contact person is too long (max 150).");

        RuleFor(x => x.Phone).MaximumLength(20)
            .Matches(ValidationPatterns.Phone).WithMessage("Phone must be 7 to 15 digits, optionally starting with +.")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.Email).MaximumLength(256)
            .EmailAddress().WithMessage("Enter a valid email address.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.GstNumber)
            .Matches(ValidationPatterns.Gst, RegexOptions.IgnoreCase).WithMessage("Enter a valid 15-character GST number.")
            .When(x => !string.IsNullOrWhiteSpace(x.GstNumber));

        RuleFor(x => x.PanNumber)
            .Matches(PanPattern, RegexOptions.IgnoreCase).WithMessage("Enter a valid 10-character PAN, for example ABCDE1234F.")
            .When(x => !string.IsNullOrWhiteSpace(x.PanNumber));

        RuleFor(x => x.Address).MaximumLength(500).WithMessage("Address is too long (max 500).");
    }
}

public abstract class ContractBodyValidator<T> : AbstractValidator<T> where T : ContractBodyDto
{
    protected ContractBodyValidator()
    {
        RuleFor(x => x.Scope).NotEmpty().WithMessage("Scope of work is required.")
            .MaximumLength(1000).WithMessage("Scope is too long (max 1000).");

        RuleFor(x => x.ContractValue)
            .GreaterThan(0).WithMessage("Contract value must be more than zero.")
            .LessThanOrEqualTo(9_999_999_999_999m).WithMessage("Contract value is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Contract value can have at most 2 decimal places.");

        RuleFor(x => x.RetentionPercent)
            .InclusiveBetween(0, 100).WithMessage("Retention must be between 0 and 100.")
            .PrecisionScale(5, 2, false).WithMessage("Retention can have at most 2 decimal places.");

        RuleFor(x => x.StartDate).NotEqual(default(DateOnly)).WithMessage("Start date is required.");
        RuleFor(x => x.EndDate).NotEqual(default(DateOnly)).WithMessage("End date is required.")
            .Must((x, end) => end >= x.StartDate).WithMessage("End date cannot be earlier than the start date.");
    }
}

public class CreateContractValidator : ContractBodyValidator<CreateContractDto>
{
    public CreateContractValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.SubcontractorId).GreaterThan(0).WithMessage("Select a subcontractor.");
    }
}

public class UpdateContractValidator : ContractBodyValidator<UpdateContractDto>
{
    public UpdateContractValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ChangeContractStatusValidator : AbstractValidator<ChangeContractStatusDto>
{
    public ChangeContractStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid status.");
    }
}

public class UpdateCompletionValidator : AbstractValidator<UpdateCompletionDto>
{
    public UpdateCompletionValidator()
    {
        RuleFor(x => x.CompletionPercent)
            .InclusiveBetween(0, 100).WithMessage("Completion must be between 0 and 100.")
            .PrecisionScale(5, 2, false).WithMessage("Completion can have at most 2 decimal places.");
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ProposeVariationValidator : AbstractValidator<ProposeVariationDto>
{
    public ProposeVariationValidator()
    {
        RuleFor(x => x.Description).NotEmpty().WithMessage("Describe the change.")
            .MaximumLength(1000).WithMessage("Description is too long (max 1000).");

        RuleFor(x => x.Amount)
            .NotEqual(0).WithMessage("The amount cannot be zero. Use a negative amount to reduce the value.")
            .InclusiveBetween(-9_999_999_999_999m, 9_999_999_999_999m).WithMessage("Amount is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Amount can have at most 2 decimal places.");
    }
}

public class ApproveVariationValidator : AbstractValidator<ApproveVariationDto>
{
    public ApproveVariationValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}

public class RejectVariationValidator : AbstractValidator<RejectVariationDto>
{
    public RejectVariationValidator()
    {
        RuleFor(x => x.Note).NotEmpty().WithMessage("Give a reason for rejecting this variation.")
            .MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}