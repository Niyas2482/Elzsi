namespace Elzsi.Api.Entities;

public class AttendanceCorrection
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long AttendanceId { get; set; }
    public AttendanceRecord Attendance { get; set; } = null!;

    public AttendanceStatus OldStatus { get; set; }
    public AttendanceStatus NewStatus { get; set; }
    public decimal? OldHoursWorked { get; set; }
    public decimal? NewHoursWorked { get; set; }
    public decimal OldOvertimeHours { get; set; }
    public decimal NewOvertimeHours { get; set; }
    public string? OldRemarks { get; set; }
    public string? NewRemarks { get; set; }

    public string Reason { get; set; } = "";
    public long CorrectedBy { get; set; }
    public DateTime CorrectedAt { get; set; } = DateTime.UtcNow;
}