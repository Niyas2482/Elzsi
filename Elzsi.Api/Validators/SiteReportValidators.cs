using Elzsi.Api.DTOs.SiteReports;
using Elzsi.Api.Helpers;
using FluentValidation;

namespace Elzsi.Api.Validators;

public class SiteReportListQueryValidator : PagedQueryValidator<SiteReportListQuery>
{
    public SiteReportListQueryValidator()
    {
        RuleFor(x => x.To)
            .Must((x, to) => to!.Value >= x.From!.Value)
            .When(x => x.From.HasValue && x.To.HasValue)
            .WithMessage("The to date cannot be earlier than the from date.");
    }
}

public class WorkforceSuggestionQueryValidator : AbstractValidator<WorkforceSuggestionQuery>
{
    public WorkforceSuggestionQueryValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.Date).NotEqual(default(DateOnly)).WithMessage("Date is required.");
    }
}

public abstract class SiteReportBodyValidator<T> : AbstractValidator<T> where T : SiteReportBodyDto
{
    protected SiteReportBodyValidator()
    {
        RuleFor(x => x.WorkCompleted).NotEmpty().WithMessage("Describe the work completed.")
            .MaximumLength(4000).WithMessage("Work completed is too long (max 4000).");

        RuleFor(x => x.WeatherCondition)
            .Must(w => SiteReportRules.NormalizeWeather(w) is not null)
            .When(x => !string.IsNullOrWhiteSpace(x.WeatherCondition))
            .WithMessage($"Weather must be one of: {string.Join(", ", SiteReportRules.Weather)}.");

        RuleFor(x => x.WorkforceCount)
            .InclusiveBetween(0, SiteReportRules.MaxWorkforce).WithMessage("Workforce count must be 0 or more.");

        RuleFor(x => x.Delays).MaximumLength(2000).WithMessage("Delays is too long (max 2000).");
        RuleFor(x => x.SafetyIssues).MaximumLength(2000).WithMessage("Safety issues is too long (max 2000).");
        RuleFor(x => x.NextDayPlan).MaximumLength(2000).WithMessage("Next-day plan is too long (max 2000).");
    }
}

public class CreateSiteReportValidator : SiteReportBodyValidator<CreateSiteReportDto>
{
    public CreateSiteReportValidator()
    {
        RuleFor(x => x.ProjectId).GreaterThan(0).WithMessage("Select a project.");
        RuleFor(x => x.ReportDate).NotEqual(default(DateOnly)).WithMessage("Report date is required.");
        RuleFor(x => x.ReportDate)
            .Must(d => d <= IndiaTime.Today).WithMessage("A report cannot be for a future date.")
            .When(x => x.ReportDate != default);
        RuleFor(x => x.ReportDate)
            .Must(d => d >= new DateOnly(2000, 1, 1)).WithMessage("Report date is not valid.")
            .When(x => x.ReportDate != default);
    }
}

public class UpdateSiteReportValidator : SiteReportBodyValidator<UpdateSiteReportDto>
{
    public UpdateSiteReportValidator()
    {
        RuleFor(x => x.RowVersion).NotEmpty().WithMessage("RowVersion is required. Send back the value you received.");
    }
}

public class ReviewSiteReportValidator : AbstractValidator<ReviewSiteReportDto>
{
    public ReviewSiteReportValidator()
    {
        RuleFor(x => x.Note).MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}

public class ReturnSiteReportValidator : AbstractValidator<ReturnSiteReportDto>
{
    public ReturnSiteReportValidator()
    {
        RuleFor(x => x.Note).NotEmpty().WithMessage("Say what needs to be fixed.")
            .MaximumLength(500).WithMessage("The note is too long (max 500).");
    }
}