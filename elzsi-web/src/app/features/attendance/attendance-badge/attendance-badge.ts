import { Component, computed, input } from '@angular/core';
import { ATTENDANCE_ICON, ATTENDANCE_LABEL } from '../attendance.constants';
import { AttendanceStatus } from '../attendance.models';

@Component({
  selector: 'app-attendance-badge',
  templateUrl: './attendance-badge.html',
  styleUrl: './attendance-badge.scss',
})
export class AttendanceBadge {
  readonly status = input.required<AttendanceStatus>();
  readonly label = computed(() => ATTENDANCE_LABEL[this.status()]);
  readonly icon = computed(() => ATTENDANCE_ICON[this.status()]);
}