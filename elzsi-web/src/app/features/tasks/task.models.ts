export type TaskStatus = 'ToDo' | 'InProgress' | 'UnderReview' | 'Completed';
export type TaskPriority = 'Low' | 'Medium' | 'High' | 'Critical';

export interface TaskDto {
  id: number;
  projectId: number;
  projectCode: string;
  projectName: string;
  projectCompleted: boolean;
  parentTaskId: number | null;
  parentTitle: string | null;
  parentStatus: TaskStatus | null;
  title: string;
  description: string | null;
  assigneeUserId: number | null;
  assigneeWorkerId: number | null;
  assigneeName: string | null;
  assigneeKind: 'User' | 'Worker' | null;
  assigneeDetail: string | null;
  priority: TaskPriority;
  startDate: string | null;
  dueDate: string;
  status: TaskStatus;
  progressPercent: number;
  isOverdue: boolean;
  completedAt: string | null;
  subTaskCount: number;
  subTasksDone: number;
  createdByName: string | null;
  createdAt: string;
  rowVersion: string;
  canEdit: boolean;
  canDelete: boolean;
  canAddSubTask: boolean;
  canUpdateProgress: boolean;
  allowedNext: TaskStatus[];
}

export interface TaskBody {
  title: string;
  description: string | null;
  priority: TaskPriority;
  startDate: string | null;
  dueDate: string;
  assigneeUserId: number | null;
  assigneeWorkerId: number | null;
}

export interface CreateTaskBody extends TaskBody {
  projectId: number;
  parentTaskId: number | null;
}

export interface UpdateTaskBody extends TaskBody {
  rowVersion: string;
}

export interface TaskOption {
  id: number;
  name: string;
  detail: string | null;
}

export interface AssigneeOptions {
  managers: TaskOption[];
  workers: TaskOption[];
  employees: TaskOption[];
}

export interface TaskSummary {
  total: number;
  toDo: number;
  inProgress: number;
  underReview: number;
  completed: number;
  overdue: number;
}

export interface TaskListQuery {
  page: number;
  pageSize: number;
  search: string;
  status: TaskStatus | '';
  priority: TaskPriority | '';
  projectId: number | null;
  level: '' | 'top' | 'sub';
  overdue: boolean;
  sortBy: string;
  sortDir: 'asc' | 'desc';
  view: 'list' | 'board';
}