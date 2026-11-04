using Elzsi.Api.DTOs.Users;
using Elzsi.Api.Helpers;
using FluentValidation;
using AppRoles = Elzsi.Api.Constants.Roles;

namespace Elzsi.Api.Validators;

public class CreateUserValidator : AbstractValidator<CreateUserDto>
{
    public CreateUserValidator()
    {
        RuleFor(x => x.Email).NotEmpty().WithMessage("Email is required.")
            .MaximumLength(256).EmailAddress().WithMessage("Enter a valid email address.");

        RuleFor(x => x.FullName).NotEmpty().WithMessage("Full name is required.")
            .MaximumLength(150).WithMessage("Full name is too long (max 150).");

        RuleFor(x => x.Phone).MaximumLength(20)
            .Matches(ValidationPatterns.Phone).WithMessage("Phone must be 7 to 15 digits, optionally starting with +.")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.Password).Custom((password, ctx) =>
        {
            if (!PasswordPolicy.IsValid(password, out var error)) ctx.AddFailure(error);
        });

        RuleFor(x => x.Roles).NotEmpty().WithMessage("Select at least one role.");
        RuleForEach(x => x.Roles)
            .Must(r => AppRoles.All.Contains(r, StringComparer.OrdinalIgnoreCase))
            .WithMessage("'{PropertyValue}' is not a valid role.");
    }
}