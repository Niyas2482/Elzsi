using Elzsi.Api.Entities;

namespace Elzsi.Api.Helpers;

public static class AttendanceRules
{
    public const int WindowDays = 7;                 // a manager can enter or correct this many days back
    public const decimal MaxHoursPerDay = 24m;       // across all projects
    public const int MaxSummaryDays = 92;

    public static bool NeedsHours(AttendanceStatus s) =>
        s is AttendanceStatus.Present or AttendanceStatus.HalfDay or AttendanceStatus.Overtime;

    /// Returns an error message, or null when the combination is fine.
    public static string? Validate(AttendanceStatus status, decimal? hours, decimal overtime)
    {
        if (!Enum.IsDefined(status)) return null;                 // the status rule reports it
        if (overtime < 0) return "Overtime hours cannot be negative.";

        if (!NeedsHours(status))
        {
            if ((hours ?? 0) > 0) return "Hours cannot be entered for Absent or Leave.";
            if (overtime > 0) return "Overtime cannot be entered for Absent or Leave.";
            return null;
        }

        if (hours is null || hours <= 0) return "Enter the hours worked.";
        if (hours > MaxHoursPerDay) return "Hours worked cannot be more than 24.";
        if (status == AttendanceStatus.HalfDay && hours > 12) return "A half day cannot be more than 12 hours.";

        if (status == AttendanceStatus.Overtime)
        {
            if (overtime <= 0) return "Enter the overtime hours.";
            if (overtime > hours) return "Overtime cannot be more than the hours worked.";
        }
        else if (overtime > 0)
        {
            return "Overtime hours are only for the Overtime status.";
        }
        return null;
    }

    /// Tidies the values after Validate: no hours for Absent or Leave, no stray overtime.
    public static (decimal? Hours, decimal Overtime) Normalize(AttendanceStatus status, decimal? hours, decimal overtime)
    {
        if (!NeedsHours(status)) return (null, 0m);
        var h = hours.HasValue ? Math.Round(hours.Value, 2) : (decimal?)null;
        var o = status == AttendanceStatus.Overtime ? Math.Round(overtime, 2) : 0m;
        return (h, o);
    }

    // Present and Overtime count as a full day, a half day counts as half.
    public static decimal WorkedDays(int present, int halfDays, int overtimeDays) =>
        present + overtimeDays + halfDays * 0.5m;
}