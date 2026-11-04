namespace Elzsi.Api.Entities;

public enum SiteReportStatus : byte { Draft = 0, Submitted = 1, Reviewed = 2, Returned = 3 }

public enum SiteReportAction : byte { Submitted = 0, Returned = 1, Reviewed = 2 }

public class SiteReport
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public DateOnly ReportDate { get; set; }
    public string? WeatherCondition { get; set; }
    public string WorkCompleted { get; set; } = "";
    public int WorkforceCount { get; set; }
    public string? Delays { get; set; }
    public string? SafetyIssues { get; set; }
    public string? NextDayPlan { get; set; }

    public SiteReportStatus Status { get; set; } = SiteReportStatus.Draft;
    public DateTime? SubmittedAt { get; set; }
    public long? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public string? ReviewNote { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }                  // the author
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

// The timeline of a report. Only ever added, never edited or deleted.
public class SiteReportEvent
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long SiteReportId { get; set; }
    public SiteReport SiteReport { get; set; } = null!;

    public SiteReportAction Action { get; set; }
    public long ActorId { get; set; }
    public DateTime ActionAt { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
}