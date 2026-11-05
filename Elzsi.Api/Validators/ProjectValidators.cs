using System.Text.RegularExpressions;
using Elzsi.Api.Constants;
using Elzsi.Api.DTOs.Projects;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public abstract class ProjectBaseValidator<T> : AbstractValidator<T> where T : ProjectBaseDto
{
    protected ProjectBaseValidator()
    {
        RuleFor(x => x.ProjectName).NotEmpty().WithMessage("Project name is required.")
            .MaximumLength(200).WithMessage("Project name is too long (max 200).");

        RuleFor(x => x.ClientId).GreaterThan(0).WithMessage("Select a client.");

        RuleFor(x => x.SiteAddress).NotEmpty().WithMessage("Site address is required.")
            .MaximumLength(500).WithMessage("Site address is too long (max 500).");

        RuleFor(x => x.City).NotEmpty().WithMessage("City is required.")
            .MaximumLength(100).WithMessage("City is too long (max 100).");

        RuleFor(x => x.Category).NotEmpty().WithMessage("Category is required.")
            .Must(c => ProjectCategories.Normalize(c) != null)
            .WithMessage($"Category must be one of: {string.Join(", ", ProjectCategories.All)}.");

        RuleFor(x => x.ManagerId).GreaterThan(0).WithMessage("Select a project manager.");

        RuleFor(x => x.StartDate).NotEqual(default(DateOnly)).WithMessage("Start date is required.");

        RuleFor(x => x.EndDate).NotEqual(default(DateOnly)).WithMessage("End date is required.")
            .Must((x, end) => end >= x.StartDate).WithMessage("End date cannot be earlier than the start date.");

        RuleFor(x => x.ApprovedBudget)
            .GreaterThanOrEqualTo(0).WithMessage("Budget cannot be negative.")
            .LessThanOrEqualTo(9_999_999_999_999m).WithMessage("Budget is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Budget can have at most 2 decimal places.");

        RuleFor(x => x.Description).MaximumLength(2000).WithMessage("Description is too long (max 2000).");
    }
}

public class CreateProjectValidator : ProjectBaseValidator<CreateProjectDto>
{
    public CreateProjectValidator()
    {
        RuleFor(x => x.ProjectCode).NotEmpty().WithMessage("Project code is required.")
            .Matches(ValidationPatterns.ProjectCode, RegexOptions.IgnoreCase)
            .WithMessage("Project code must be 2 to 30 characters: letters, digits, - _ /");
    }
}

public class UpdateProjectValidator : ProjectBaseValidator<UpdateProjectDto>
{
    public UpdateProjectValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ChangeStatusValidator : AbstractValidator<ChangeStatusDto>
{
    public ChangeStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid status.");
    }
}

public class AddProjectMemberValidator : AbstractValidator<AddProjectMemberDto>
{
    public AddProjectMemberValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0).WithMessage("Select a user.");
    }
}