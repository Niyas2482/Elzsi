using Elzsi.Api.DTOs.Common;
using Elzsi.Api.Entities;

namespace Elzsi.Api.DTOs.Attendance;

// ---------- what comes in ----------

public abstract class AttendanceValuesDto
{
    public AttendanceStatus Status { get; set; }
    public decimal? HoursWorked { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Remarks { get; set; }
}

public class MarkAttendanceDto : AttendanceValuesDto
{
    public long ProjectId { get; set; }
    public long WorkerId { get; set; }
    public DateOnly AttendanceDate { get; set; }
}

public class BulkEntryDto : AttendanceValuesDto
{
    public long WorkerId { get; set; }
}

public class BulkMarkAttendanceDto
{
    public long ProjectId { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public List<BulkEntryDto> Entries { get; set; } = new();
}

public class CorrectAttendanceDto : AttendanceValuesDto
{
    public string Reason { get; set; } = "";
    // Send back the RowVersion you received. It stops two people overwriting each other.
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();
}

public class AttendanceListQuery : PagedQuery
{
    public long? ProjectId { get; set; }
    public long? WorkerId { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public AttendanceStatus? Status { get; set; }
}

public class DaySheetQuery
{
    public long ProjectId { get; set; }
    public DateOnly Date { get; set; }
}

public class AttendanceSummaryQuery
{
    public long ProjectId { get; set; }
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
}

// ---------- what goes out ----------

public class BulkAttendanceResultDto
{
    public int Created { get; set; }
}

public class AttendanceDto
{
    public long Id { get; set; }
    public long WorkerId { get; set; }
    public string WorkerCode { get; set; } = "";
    public string WorkerName { get; set; } = "";
    public string TradeName { get; set; } = "";
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public bool ProjectCompleted { get; set; }
    public DateOnly AttendanceDate { get; set; }
    public AttendanceStatus Status { get; set; }
    public decimal? HoursWorked { get; set; }
    public decimal OvertimeHours { get; set; }
    public string? Remarks { get; set; }
    public string? MarkedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public int CorrectionCount { get; set; }
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    // Worked out by the server for the current user, so the screens never guess.
    public bool CanCorrect { get; set; }
    public string? CorrectBlockedReason { get; set; }
}

public class CorrectionDto
{
    public long Id { get; set; }
    public AttendanceStatus OldStatus { get; set; }
    public AttendanceStatus NewStatus { get; set; }
    public decimal? OldHoursWorked { get; set; }
    public decimal? NewHoursWorked { get; set; }
    public decimal OldOvertimeHours { get; set; }
    public decimal NewOvertimeHours { get; set; }
    public string? OldRemarks { get; set; }
    public string? NewRemarks { get; set; }
    public string Reason { get; set; } = "";
    public string? CorrectedByName { get; set; }
    public DateTime CorrectedAt { get; set; }
}

public class WorkerForDay
{
    public long Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Trade { get; set; } = "";
    public WorkerStatus Status { get; set; }
}

public class DaySheetRowDto
{
    public long WorkerId { get; set; }
    public string WorkerCode { get; set; } = "";
    public string WorkerName { get; set; } = "";
    public string Trade { get; set; } = "";
    public decimal OtherProjectHours { get; set; }          // hours already marked that day on other projects
    public AttendanceDto? Attendance { get; set; }          // empty when not marked yet
}

public class DaySheetDto
{
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public DateOnly Date { get; set; }
    public bool CanMark { get; set; }
    public string? Reason { get; set; }                     // why CanMark is false
    public List<DaySheetRowDto> Rows { get; set; } = new();
}

public class SummaryRowDto
{
    public long WorkerId { get; set; }
    public string WorkerCode { get; set; } = "";
    public string WorkerName { get; set; } = "";
    public string Trade { get; set; } = "";
    public int PresentDays { get; set; }
    public int HalfDays { get; set; }
    public int OvertimeDays { get; set; }
    public int AbsentDays { get; set; }
    public int LeaveDays { get; set; }
    public int DaysMarked { get; set; }
    public decimal WorkedDays { get; set; }
    public decimal TotalHours { get; set; }
    public decimal OvertimeHours { get; set; }
}

public class AttendanceSummaryDto
{
    public long ProjectId { get; set; }
    public string ProjectCode { get; set; } = "";
    public string ProjectName { get; set; } = "";
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public List<SummaryRowDto> Rows { get; set; } = new();
    public SummaryRowDto Totals { get; set; } = new();
}

public class CsvFile
{
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public string FileName { get; set; } = "";
}