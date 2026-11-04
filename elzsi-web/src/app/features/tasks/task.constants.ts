import { TaskPriority, TaskStatus } from './task.models';

export const TASK_STATUSES: TaskStatus[] = ['ToDo', 'InProgress', 'UnderReview', 'Completed'];
export const TASK_PRIORITIES: TaskPriority[] = ['Low', 'Medium', 'High', 'Critical'];

export const TASK_STATUS_LABEL: Record<TaskStatus, string> = {
  ToDo: 'To do',
  InProgress: 'In progress',
  UnderReview: 'Under review',
  Completed: 'Completed',
};

// Icons let status be understood without relying on colour alone.
export const TASK_STATUS_ICON: Record<TaskStatus, string> = {
  ToDo: '○',
  InProgress: '▶',
  UnderReview: '◎',
  Completed: '✔',
};

export const TASK_PRIORITY_LABEL: Record<TaskPriority, string> = {
  Low: 'Low',
  Medium: 'Medium',
  High: 'High',
  Critical: 'Critical',
};

export const TASK_PRIORITY_ICON: Record<TaskPriority, string> = {
  Low: '↓',
  Medium: '–',
  High: '↑',
  Critical: '⚠',
};

/** The words on the status buttons. */
export function actionLabel(from: TaskStatus, to: TaskStatus): string {
  if (from === 'ToDo' && to === 'InProgress') return 'Start work';
  if (from === 'InProgress' && to === 'ToDo') return 'Move back to To do';
  if (from === 'InProgress' && to === 'UnderReview') return 'Send for review';
  if (from === 'UnderReview' && to === 'InProgress') return 'Return for changes';
  if (to === 'Completed') return 'Approve and complete';
  return `Move to ${TASK_STATUS_LABEL[to]}`;
}

// Sort keys the API understands.
export const TASK_SORT_KEYS = ['title', 'project', 'due', 'priority', 'status', 'progress', 'created'];
export const TASK_PAGE_SIZES = [10, 20, 50, 100];