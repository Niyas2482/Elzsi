export type AttendanceStatus = 'Present' | 'Absent' | 'HalfDay' | 'Overtime' | 'Leave';

export interface AttendanceDto {
  id: number;
  workerId: number;
  workerCode: string;
  workerName: string;
  tradeName: string;
  projectId: number;
  projectCode: string;
  projectName: string;
  projectCompleted: boolean;
  attendanceDate: string;
  status: AttendanceStatus;
  hoursWorked: number | null;
  overtimeHours: number;
  remarks: string | null;
  markedByName: string | null;
  createdAt: string;
  updatedAt: string | null;
  correctionCount: number;
  rowVersion: string;
  canCorrect: boolean;
  correctBlockedReason: string | null;
}

export interface CorrectionDto {
  id: number;
  oldStatus: AttendanceStatus;
  newStatus: AttendanceStatus;
  oldHoursWorked: number | null;
  newHoursWorked: number | null;
  oldOvertimeHours: number;
  newOvertimeHours: number;
  oldRemarks: string | null;
  newRemarks: string | null;
  reason: string;
  correctedByName: string | null;
  correctedAt: string;
}

export interface DaySheetRow {
  workerId: number;
  workerCode: string;
  workerName: string;
  trade: string;
  otherProjectHours: number;
  attendance: AttendanceDto | null;
}

export interface DaySheet {
  projectId: number;
  projectCode: string;
  projectName: string;
  date: string;
  canMark: boolean;
  reason: string | null;
  rows: DaySheetRow[];
}

export interface BulkEntry {
  workerId: number;
  status: AttendanceStatus;
  hoursWorked: number | null;
  overtimeHours: number;
  remarks: string | null;
}

export interface BulkResult {
  created: number;
}

export interface CorrectBody {
  status: AttendanceStatus;
  hoursWorked: number | null;
  overtimeHours: number;
  remarks: string | null;
  reason: string;
  rowVersion: string;
}

export interface SummaryRow {
  workerId: number;
  workerCode: string;
  workerName: string;
  trade: string;
  presentDays: number;
  halfDays: number;
  overtimeDays: number;
  absentDays: number;
  leaveDays: number;
  daysMarked: number;
  workedDays: number;
  totalHours: number;
  overtimeHours: number;
}

export interface AttendanceSummary {
  projectId: number;
  projectCode: string;
  projectName: string;
  from: string;
  to: string;
  rows: SummaryRow[];
  totals: SummaryRow;
}

export interface AttendanceListQuery {
  page: number;
  pageSize: number;
  search: string;
  projectId: number | null;
  status: AttendanceStatus | '';
  from: string;
  to: string;
  sortBy: string;
  sortDir: 'asc' | 'desc';
}