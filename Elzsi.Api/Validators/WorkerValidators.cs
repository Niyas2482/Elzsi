using Elzsi.Api.DTOs.Workers;
using Elzsi.Api.Entities;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class WorkerListQueryValidator : PagedQueryValidator<WorkerListQuery> { }

public abstract class WorkerBaseValidator<T> : AbstractValidator<T> where T : WorkerBodyDto
{
    protected WorkerBaseValidator()
    {
        RuleFor(x => x.FullName).NotEmpty().WithMessage("Worker name is required.")
            .MaximumLength(150).WithMessage("Worker name is too long (max 150).");

        RuleFor(x => x.Phone).MaximumLength(20)
            .Matches(ValidationPatterns.Phone).WithMessage("Phone must be 7 to 15 digits, optionally starting with +.")
            .When(x => !string.IsNullOrWhiteSpace(x.Phone));

        RuleFor(x => x.TradeId).GreaterThan(0).WithMessage("Select a trade.");

        RuleFor(x => x.WageType).IsInEnum().WithMessage("Select a wage type.");

        RuleFor(x => x.WageRate)
            .GreaterThanOrEqualTo(0).WithMessage("Wage rate cannot be negative.")
            .LessThanOrEqualTo(10_000_000m).WithMessage("Wage rate is too large.")
            .PrecisionScale(18, 2, false).WithMessage("Wage rate can have at most 2 decimal places.");

        RuleFor(x => x.JoiningDate).NotEqual(default(DateOnly)).WithMessage("Joining date is required.")
            .Must(d => d >= new DateOnly(2000, 1, 1) && d <= IndiaTime.Today.AddDays(30))
            .WithMessage("Joining date is not valid.");
    }
}

public class CreateWorkerValidator : WorkerBaseValidator<CreateWorkerDto>
{
    public CreateWorkerValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).When(x => x.ProjectId.HasValue)
            .WithMessage("Select a valid project.");
    }
}

public class UpdateWorkerValidator : WorkerBaseValidator<UpdateWorkerDto>
{
    public UpdateWorkerValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ChangeWorkerStatusValidator : AbstractValidator<ChangeWorkerStatusDto>
{
    public ChangeWorkerStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid status.");
        RuleFor(x => x.LeavingDate).NotNull().WithMessage("Leaving date is required.")
            .When(x => x.Status == WorkerStatus.Left);
    }
}

public class AddAssignmentValidator : AbstractValidator<AddAssignmentDto>
{
    public AddAssignmentValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.FromDate).NotEqual(default(DateOnly)).WithMessage("Start date is required.");
        RuleFor(x => x.ToDate)
            .Must((x, to) => to!.Value >= x.FromDate).When(x => x.ToDate.HasValue)
            .WithMessage("End date cannot be earlier than the start date.");
    }
}

public class EndAssignmentValidator : AbstractValidator<EndAssignmentDto>
{
    public EndAssignmentValidator()
    {
        RuleFor(x => x.ToDate).NotEqual(default(DateOnly)).WithMessage("End date is required.");
    }
}

public class SaveTradeValidator : AbstractValidator<SaveTradeDto>
{
    public SaveTradeValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Trade name is required.")
            .MaximumLength(100).WithMessage("Trade name is too long (max 100).");
    }
}