using System.Text.RegularExpressions;
using Elzsi.Api.DTOs.Auth;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class ForgotPasswordValidator : AbstractValidator<ForgotPasswordDto>
{
    public ForgotPasswordValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Enter a valid email address.")
            .MaximumLength(256).WithMessage("Email is too long.");
    }
}

public class ResetPasswordValidator : AbstractValidator<ResetPasswordDto>
{
    private static readonly Regex PwRegex =
        new(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^a-zA-Z\d]).{8,}$");

    public ResetPasswordValidator()
    {
        RuleFor(x => x.Token)
            .NotEmpty().WithMessage("Token is required.");
        RuleFor(x => x.NewPassword)
            .NotEmpty().WithMessage("Password is required.")
            .Must(p => PwRegex.IsMatch(p))
            .WithMessage("Password needs 8+ characters, upper and lowercase, a number, and a special character.");
    }
}