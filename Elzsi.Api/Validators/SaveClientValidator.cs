using System.Text.RegularExpressions;
using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class SaveClientValidator : AbstractValidator<SaveClientDto>
{
    public SaveClientValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Client name is required.")
            .MaximumLength(200).WithMessage("Client name is too long (max 200).");

        RuleFor(x => x.Phone).MaximumLength(20)
            .Matches(ValidationPatterns.Phone).WithMessage("Phone must be 7 to 15 digits, optionally starting with +.")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.Email).MaximumLength(256)
            .EmailAddress().WithMessage("Enter a valid email address.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.GstNumber)
            .Matches(ValidationPatterns.Gst, RegexOptions.IgnoreCase).WithMessage("Enter a valid 15-character GST number.")
            .When(x => !string.IsNullOrWhiteSpace(x.GstNumber));
    }
}