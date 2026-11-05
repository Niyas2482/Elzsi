using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.SiteReports;

public abstract class SiteReportBodyDto
{
    public string? WeatherCondition { get; set; }
    public string WorkCompleted { get; set; } = "";
    public int WorkforceCount { get; set; }
    public string? Delays { get; set; }
    public string? SafetyIssues { get; set; }
    public string? NextDayPlan { get; set; }
}

public class CreateSiteReportDto : SiteReportBodyDto
{
    public long ProjectId { get; set; }
    public DateOnly ReportDate { get; set; }
}

public class UpdateSiteReportDto : SiteReportBodyDto
{
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class ReviewSiteReportDto
{
    public string? Note { get; set; }
}

public class ReturnSiteReportDto
{
    public string Note { get; set; } = "";
}

public class SiteReportListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public SiteReportStatus? Status { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public bool? Mine { get; set; }
}

public class WorkforceSuggestionQuery
{
    public long ProjectId { get; set; }
    public DateOnly Date { get; set; }
}

public class WorkforceSuggestionDto
{
    public long ProjectId { get; set; }
    public DateOnly Date { get; set; }
    public int AssignedWorkers { get; set; }      // workers on the project that day
    public int MarkedWorkers { get; set; }        // attendance records saved that day
    public int WorkersOnSite { get; set; }        // present, half day or overtime
}

public class SiteReportDto
{
    public long Id { get; set; }
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public DateOnly ReportDate { get; set; }
    public string? WeatherCondition { get; set; }
    public string WorkCompleted { get; set; } = "";
    public int WorkforceCount { get; set; }
    public string? Delays { get; set; }
    public string? SafetyIssues { get; set; }
    public string? NextDayPlan { get; set; }
    public SiteReportStatus Status { get; set; }
    public long CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Worked out by the server for the current user, so the screens never guess.
    public bool IsMine { get; set; }
    public bool CanEdit { get; set; }
    public bool CanSubmit { get; set; }
    public bool CanDiscard { get; set; }
    public bool CanReview { get; set; }
}

public class SiteReportEventDto
{
    public long Id { get; set; }
    public SiteReportAction Action { get; set; }
    public string? ActorName { get; set; }
    public DateTime ActionAt { get; set; }
    public string? Note { get; set; }
}