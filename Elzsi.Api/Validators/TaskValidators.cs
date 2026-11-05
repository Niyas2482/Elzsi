using Elzsi.Api.DTOs.Tasks;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class TaskListQueryValidator : PagedQueryValidator<TaskListQuery> { }

public abstract class TaskBodyValidator<T> : AbstractValidator<T> where T : TaskBodyDto
{
    protected TaskBodyValidator()
    {
        RuleFor(x => x.Title).NotEmpty().WithMessage("Task title is required.")
            .MaximumLength(200).WithMessage("Task title is too long (max 200).");

        RuleFor(x => x.Description).MaximumLength(2000).WithMessage("Description is too long (max 2000).");

        RuleFor(x => x.Priority).IsInEnum().WithMessage("Select a priority.");

        RuleFor(x => x.DueDate).NotEqual(default(DateOnly)).WithMessage("Due date is required.")
            .Must(d => d >= new DateOnly(2000, 1, 1) && d <= new DateOnly(2100, 12, 31))
            .WithMessage("Due date is not valid.");

        RuleFor(x => x.StartDate)
            .Must((x, start) => start!.Value <= x.DueDate).When(x => x.StartDate.HasValue)
            .WithMessage("Start date cannot be after the due date.");

        RuleFor(x => x.AssigneeUserId).GreaterThan(0).When(x => x.AssigneeUserId.HasValue)
            .WithMessage("Select a valid assignee.");
        RuleFor(x => x.AssigneeWorkerId).GreaterThan(0).When(x => x.AssigneeWorkerId.HasValue)
            .WithMessage("Select a valid assignee.");

        RuleFor(x => x).Must(x => !(x.AssigneeUserId.HasValue && x.AssigneeWorkerId.HasValue))
            .OverridePropertyName("Assignee")
            .WithMessage("Choose either an employee or a worker, not both.");
    }
}

public class CreateTaskValidator : TaskBodyValidator<CreateTaskDto>
{
    public CreateTaskValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.ParentTaskId).GreaterThan(0).When(x => x.ParentTaskId.HasValue)
            .WithMessage("Select a valid main task.");
    }
}

public class UpdateTaskValidator : TaskBodyValidator<UpdateTaskDto>
{
    public UpdateTaskValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ChangeTaskStatusValidator : AbstractValidator<ChangeTaskStatusDto>
{
    public ChangeTaskStatusValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid status.");
    }
}

public class UpdateTaskProgressValidator : AbstractValidator<UpdateTaskProgressDto>
{
    public UpdateTaskProgressValidator()
    {
        RuleFor(x => x.ProgressPercent).InclusiveBetween(0, 100).WithMessage("Progress must be between 0 and 100.");
    }
}