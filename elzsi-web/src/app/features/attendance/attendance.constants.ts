import { AttendanceStatus } from './attendance.models';

export const ATTENDANCE_STATUSES: AttendanceStatus[] = ['Present', 'Absent', 'HalfDay', 'Overtime', 'Leave'];

export const ATTENDANCE_LABEL: Record<AttendanceStatus, string> = {
  Present: 'Present',
  Absent: 'Absent',
  HalfDay: 'Half day',
  Overtime: 'Overtime',
  Leave: 'Leave',
};

// Icons let status be understood without relying on colour alone.
export const ATTENDANCE_ICON: Record<AttendanceStatus, string> = {
  Present: '✔',
  Absent: '✖',
  HalfDay: '◐',
  Overtime: '⏱',
  Leave: '☂',
};

export const WINDOW_DAYS = 7;
export const MAX_SUMMARY_DAYS = 92;

export function needsHours(s: AttendanceStatus | ''): boolean {
  return s === 'Present' || s === 'HalfDay' || s === 'Overtime';
}

/** The values filled in when a status is chosen. The user can change them. */
export function defaultsFor(s: AttendanceStatus | ''): { hours: number | null; overtime: number } {
  switch (s) {
    case 'Present': return { hours: 8, overtime: 0 };
    case 'HalfDay': return { hours: 4, overtime: 0 };
    case 'Overtime': return { hours: 10, overtime: 2 };
    default: return { hours: null, overtime: 0 };
  }
}

/** The same rules as the API (AttendanceRules.cs). The API still checks them. */
export function validateEntry(status: AttendanceStatus | '', hours: number | null, overtime: number): string | null {
  if (!status) return null;
  const ot = overtime ?? 0;
  if (ot < 0) return 'Overtime hours cannot be negative.';

  if (!needsHours(status)) {
    if ((hours ?? 0) > 0) return 'Hours cannot be entered for Absent or Leave.';
    if (ot > 0) return 'Overtime cannot be entered for Absent or Leave.';
    return null;
  }

  if (hours === null || hours === undefined || Number.isNaN(hours) || hours <= 0) return 'Enter the hours worked.';
  if (hours > 24) return 'Hours worked cannot be more than 24.';
  if (!hasAtMostTwoDecimals(hours) || !hasAtMostTwoDecimals(ot)) return 'Use at most 2 decimal places.';
  if (status === 'HalfDay' && hours > 12) return 'A half day cannot be more than 12 hours.';

  if (status === 'Overtime') {
    if (ot <= 0) return 'Enter the overtime hours.';
    if (ot > hours) return 'Overtime cannot be more than the hours worked.';
  } else if (ot > 0) {
    return 'Overtime hours are only for the Overtime status.';
  }
  return null;
}

function hasAtMostTwoDecimals(n: number): boolean {
  return Math.abs(Math.round(n * 100) - n * 100) < 1e-6;
}

/** "Present · 8 h" or "Overtime · 10 h · OT 2 h". */
export function describeEntry(status: AttendanceStatus, hours: number | null, overtime: number): string {
  let text = ATTENDANCE_LABEL[status];
  if (hours !== null && hours !== undefined) text += ` · ${hours} h`;
  if (overtime > 0) text += ` · OT ${overtime} h`;
  return text;
}

// Sort keys the API understands.
export const ATTENDANCE_SORT_KEYS = ['date', 'worker', 'project', 'status', 'hours', 'created'];
export const ATTENDANCE_PAGE_SIZES = [10, 20, 50, 100];