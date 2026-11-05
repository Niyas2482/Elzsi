namespace Elzsi.Api.Entities;

public enum AttendanceStatus : byte { Present = 0, Absent = 1, HalfDay = 2, Overtime = 3, Leave = 4 }

public class AttendanceRecord
{
    public long Id { get; set; }
    public long OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;

    public long WorkerId { get; set; }
    public Worker Worker { get; set; } = null!;

    public long ProjectId { get; set; }
    public Project Project { get; set; } = null!;

    public DateOnly AttendanceDate { get; set; }
    public AttendanceStatus Status { get; set; }
    public decimal? HoursWorked { get; set; }          // empty for Absent and Leave
    public decimal OvertimeHours { get; set; }
    public string? Remarks { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public long CreatedBy { get; set; }                // who marked it
    public DateTime? UpdatedAt { get; set; }
    public long? UpdatedBy { get; set; }

    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public List<AttendanceCorrection> Corrections { get; set; } = new();
}