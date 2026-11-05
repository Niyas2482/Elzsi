import { Component, computed, input } from '@angular/core';
import { TASK_PRIORITY_ICON, TASK_PRIORITY_LABEL, TASK_STATUS_ICON, TASK_STATUS_LABEL } from '../task.constants';
import { TaskPriority, TaskStatus } from '../task.models';

@Component({
  selector: 'app-task-badge',
  templateUrl: './task-badge.html',
  styleUrl: './task-badge.scss',
})
export class TaskBadge {
  readonly kind = input.required<'status' | 'priority'>();
  readonly value = input.required<string>();

  readonly label = computed(() =>
    this.kind() === 'status'
      ? TASK_STATUS_LABEL[this.value() as TaskStatus]
      : TASK_PRIORITY_LABEL[this.value() as TaskPriority],
  );
  readonly icon = computed(() =>
    this.kind() === 'status'
      ? TASK_STATUS_ICON[this.value() as TaskStatus]
      : TASK_PRIORITY_ICON[this.value() as TaskPriority],
  );
}