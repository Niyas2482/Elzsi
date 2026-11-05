using Elzsi.Api.DTOs.Attendance;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class AttendanceListQueryValidator : PagedQueryValidator<AttendanceListQuery>
{
    public AttendanceListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");

        RuleFor(x => x.From)
            .Must((x, f) => x.To!.Value.DayNumber - f!.Value.DayNumber <= 366)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The date range cannot be longer than one year.");
    }
}

public class DaySheetQueryValidator : AbstractValidator<DaySheetQuery>
{
    public DaySheetQueryValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.Date).NotEqual(default(DateOnly)).WithMessage("Date is required.");
    }
}

public class AttendanceSummaryQueryValidator : AbstractValidator<AttendanceSummaryQuery>
{
    public AttendanceSummaryQueryValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.From).NotEqual(default(DateOnly)).WithMessage("From date is required.");
        RuleFor(x => x.To).NotEqual(default(DateOnly)).WithMessage("To date is required.");

        RuleFor(x => x.To)
            .Must((x, to) => to >= x.From)
            .When(x => x.From != default && x.To != default)
            .WithMessage("The to date cannot be earlier than the from date.");

        RuleFor(x => x.To)
            .Must((x, to) => to.DayNumber - x.From.DayNumber + 1 <= AttendanceRules.MaxSummaryDays)
            .When(x => x.From != default && x.To != default && x.To >= x.From)
            .WithMessage($"The range can be {AttendanceRules.MaxSummaryDays} days at most.");
    }
}

// The rules every entry shares: a single mark, a row of a bulk save, and a correction.
public abstract class AttendanceValuesValidator<T> : AbstractValidator<T> where T : AttendanceValuesDto
{
    protected AttendanceValuesValidator()
    {
        RuleFor(x => x.Status).IsInEnum().WithMessage("Select a status.");

        RuleFor(x => x.HoursWorked).PrecisionScale(4, 2, false)
            .WithMessage("Hours can have at most 2 decimal places.")
            .When(x => x.HoursWorked.HasValue);

        RuleFor(x => x.OvertimeHours).PrecisionScale(4, 2, false)
            .WithMessage("Overtime can have at most 2 decimal places.");

        RuleFor(x => x.Remarks).MaximumLength(500).WithMessage("Remarks are too long (max 500).");

        RuleFor(x => x).Custom((x, ctx) =>
        {
            var problem = AttendanceRules.Validate(x.Status, x.HoursWorked, x.OvertimeHours);
            if (problem is not null) ctx.AddFailure("HoursWorked", problem);
        });
    }
}

public class MarkAttendanceValidator : AttendanceValuesValidator<MarkAttendanceDto>
{
    public MarkAttendanceValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.WorkerId).GreaterThan(0).WithMessage("Select a worker.");
        RuleFor(x => x.AttendanceDate).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        RuleFor(x => x.AttendanceDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("Attendance cannot be marked for a future date.")
            .When(x => x.AttendanceDate != default);
        RuleFor(x => x.AttendanceDate)
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("Date is not valid.")
            .When(x => x.AttendanceDate != default);
    }
}

public class BulkEntryValidator : AttendanceValuesValidator<BulkEntryDto>
{
    public BulkEntryValidator()
    {
        RuleFor(x => x.WorkerId).GreaterThan(0).WithMessage("Select a worker.");
    }
}

public class BulkMarkAttendanceValidator : AbstractValidator<BulkMarkAttendanceDto>
{
    public BulkMarkAttendanceValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.AttendanceDate).NotEqual(default(DateOnly)).WithMessage("Date is required.");
        RuleFor(x => x.AttendanceDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("Attendance cannot be marked for a future date.")
            .When(x => x.AttendanceDate != default);
        RuleFor(x => x.AttendanceDate)
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("Date is not valid.")
            .When(x => x.AttendanceDate != default);

        RuleFor(x => x.Entries)
            .NotEmpty().WithMessage("Add at least one entry.")
            .Must(e => e.Count <= 500).WithMessage("A bulk save can have 500 entries at most.");
        RuleFor(x => x.Entries)
            .Must(e => e.Select(x => x.WorkerId).Distinct().Count() == e.Count)
            .WithMessage("A worker appears more than once.")
            .When(x => x.Entries is { Count: > 0 });

        RuleForEach(x => x.Entries).SetValidator(new BulkEntryValidator());
    }
}

public class CorrectAttendanceValidator : AttendanceValuesValidator<CorrectAttendanceDto>
{
    public CorrectAttendanceValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");

        // Empty or spaces only: refused.
        RuleFor(x => x.Reason).NotEmpty().WithMessage("A reason is required.");

        // Too short: refused. This rule runs only when there is some text.
        RuleFor(x => x.Reason)
            .Must(r => r.Trim().Length >= 5).WithMessage("Give a reason of at least 5 characters.")
            .When(x => !string.IsNullOrWhiteSpace(x.Reason));

        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason is too long (max 500).");
    }
}